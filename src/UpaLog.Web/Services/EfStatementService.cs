using System.Globalization;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using UpaLog.Web.Data;
using UpaLog.Web.Models;
using UpaLog.Web.Models.Entities;

namespace UpaLog.Web.Services;

public class EfStatementService : IStatementService
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
    private static readonly string[] PeriodMonthFormats =
    [
        "MMMM yyyy",
        "MMM yyyy",
        "yyyy-MM",
        "MM/yyyy",
        "M/yyyy"
    ];

    private readonly AppDbContext _db;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public EfStatementService(AppDbContext db, IHttpContextAccessor httpContextAccessor)
    {
        _db = db;
        _httpContextAccessor = httpContextAccessor;
    }

    public StatementsViewModel Get(int? id)
    {
        var landlordId = GetCurrentLandlordId();
        var today = DateOnly.FromDateTime(DateTime.Today);
        var defaultPeriod = today.ToString("MMMM yyyy", Invariant);

        var activeTenants = _db.Tenants
            .AsNoTracking()
            .Where(t => t.IsActive && t.Room.IsOccupied && !t.Room.IsArchived && t.Room.Property.LandlordId == landlordId)
            .Include(t => t.Room)
            .OrderBy(t => t.Room.Id)
            .ToList();

        var tenantOptions = activeTenants.Select(t => new TenantOption
        {
            Value = t.Id.ToString(Invariant),
            Text = $"{t.Room.RoomNumber} · {t.FullName}"
        }).ToList();

        var statements = _db.BillingStatements
            .AsNoTracking()
            .Where(s => s.Room.Property.LandlordId == landlordId)
            .Include(s => s.Tenant)
            .Include(s => s.Room)
                .ThenInclude(r => r.Property)
            .OrderByDescending(s => s.IssuedDate)
            .ThenByDescending(s => s.Id)
            .ToList();

        var history = statements.Select(s => new StatementRow
        {
            Id = s.Id,
            Room = s.Room.RoomNumber,
            Tenant = s.Tenant.FullName,
            Period = s.BillingPeriod,
            Total = FormatPeso(s.TotalDueCentavos),
            Generated = s.IssuedDate.ToString("MMM d, yyyy", Invariant)
        }).ToList();

        var selected = id.HasValue
            ? statements.FirstOrDefault(s => s.Id == id.Value) ?? statements.FirstOrDefault()
            : statements.FirstOrDefault();

        if (selected is null)
        {
            var property = _db.Properties
                .AsNoTracking()
                .Where(p => p.LandlordId == landlordId)
                .OrderBy(p => p.Id)
                .FirstOrDefault();

            return new StatementsViewModel
            {
                Tenants = tenantOptions,
                DefaultPeriod = defaultPeriod,
                History = history,
                Selected = new StatementDetail
                {
                    Number = "—",
                    Property = property?.Name ?? "Upa Log",
                    Address = property?.Address ?? "—",
                    Room = "—",
                    Tenant = "No statements generated yet",
                    Period = defaultPeriod,
                    DueDate = "—",
                    Issued = "—",
                    PreviousBalance = FormatPeso(0),
                    PaymentsReceived = FormatPeso(0),
                    TotalDue = FormatPeso(0),
                    Items = new List<StatementItem>(),
                    Refs = new List<ProviderRef>()
                }
            };
        }

        var periodMonthStart = TryParsePeriodMonth(selected.BillingPeriod);

        var tenantCharges = _db.Charges
            .AsNoTracking()
            .Where(c =>
                c.TenantId == selected.TenantId &&
                c.RoomId == selected.RoomId &&
                c.Room.Property.LandlordId == landlordId)
            .Include(c => c.UtilityBill)
            .OrderBy(c => c.DueDate)
            .ThenBy(c => c.Id)
            .ToList();

        var currentPeriodCharges = tenantCharges
            .Where(c => BelongsToStatementPeriod(c, selected.BillingPeriod, periodMonthStart))
            .ToList();

        var items = currentPeriodCharges.Select(c => new StatementItem
        {
            Item = string.Equals(c.ChargeType, "Rent", StringComparison.OrdinalIgnoreCase)
                ? "Monthly rent"
                : c.ChargeType,
            Detail = string.IsNullOrWhiteSpace(c.Description) ? c.BillingPeriod : c.Description,
            Amount = FormatPeso(c.AmountCentavos)
        }).ToList();

        var providerBills = currentPeriodCharges
            .Where(c => c.UtilityBill is not null && c.UtilityBill.PropertyId == selected.Room.PropertyId)
            .Select(c => c.UtilityBill!)
            .GroupBy(b => b.Id)
            .Select(g => g.First())
            .OrderBy(b => b.Id)
            .ToList();

        if (providerBills.Count == 0 && periodMonthStart.HasValue)
        {
            var monthStart = periodMonthStart.Value;
            var nextMonthStart = monthStart.AddMonths(1);

            providerBills = _db.UtilityBills
                .AsNoTracking()
                .Where(b =>
                    b.PropertyId == selected.Room.PropertyId &&
                    b.Property.LandlordId == landlordId &&
                    b.IsSplitConfirmed &&
                    b.DueDate >= monthStart &&
                    b.DueDate < nextMonthStart &&
                    b.MeterReadings.Any(m => m.RoomId == selected.RoomId))
                .OrderBy(b => b.Id)
                .ToList();
        }

        var refs = providerBills.Select(b => new ProviderRef
        {
            Utility = b.UtilityType,
            Provider = b.Provider,
            Account = string.IsNullOrWhiteSpace(b.AccountNumber) ? "—" : b.AccountNumber,
            BillNo = string.IsNullOrWhiteSpace(b.BillNumber) ? "—" : b.BillNumber,
            Period = b.BillPeriod,
            BillTotal = FormatPeso(b.TotalAmountCentavos)
        }).ToList();

        return new StatementsViewModel
        {
            Tenants = tenantOptions,
            DefaultPeriod = defaultPeriod,
            History = history,
            Selected = new StatementDetail
            {
                Number = selected.StatementNumber,
                Property = selected.Room.Property.Name,
                Address = selected.Room.Property.Address,
                Room = selected.Room.RoomNumber,
                Tenant = selected.Tenant.FullName,
                Period = selected.BillingPeriod,
                DueDate = selected.DueDate.ToString("MMM d, yyyy", Invariant),
                Issued = selected.IssuedDate.ToString("MMM d, yyyy", Invariant),
                PreviousBalance = FormatPeso(selected.PreviousBalanceCentavos),
                PaymentsReceived = FormatPeso(selected.PaymentsReceivedCentavos),
                TotalDue = FormatPeso(selected.TotalDueCentavos),
                Items = items,
                Refs = refs
            }
        };
    }

    public int Generate(StatementRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var landlordId = GetCurrentLandlordId();
        var currentUserId = GetCurrentUserId();

        if (request.TenantId <= 0)
            throw new ArgumentOutOfRangeException(nameof(request), "A valid tenant is required.");

        var period = request.Period?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(period))
            throw new ArgumentException("Billing period is required.", nameof(request));

        period = Truncate(period, 50);

        using var tx = _db.Database.BeginTransaction();

        var tenant = _db.Tenants
            .Where(t => t.Id == request.TenantId && t.Room.Property.LandlordId == landlordId)
            .Include(t => t.Room)
                .ThenInclude(r => r.Property)
            .Include(t => t.Charges)
                .ThenInclude(c => c.PaymentAllocations)
            .Include(t => t.Charges)
                .ThenInclude(c => c.UtilityBill)
            .FirstOrDefault();

        if (tenant is null)
            throw new InvalidOperationException($"Tenant {request.TenantId} was not found.");

        var today = DateOnly.FromDateTime(DateTime.Today);
        var periodMonthStart = TryParsePeriodMonth(period);

        var roomCharges = tenant.Charges
            .Where(c => c.RoomId == tenant.RoomId)
            .ToList();

        var currentPeriodCharges = roomCharges
            .Where(c => BelongsToStatementPeriod(c, period, periodMonthStart))
            .ToList();

        var currentChargeIds = currentPeriodCharges.Select(c => c.Id).ToHashSet();

        var priorCutoff = periodMonthStart ?? today;
        var priorCharges = roomCharges
            .Where(c => !currentChargeIds.Contains(c.Id) && c.DueDate < priorCutoff)
            .ToList();

        // Any provider UtilityBill linked to this statement's utility charges must be confirmed with an attachment.
        foreach (var utilityCharge in currentPeriodCharges.Where(c => c.UtilityBill is not null))
        {
            var bill = utilityCharge.UtilityBill!;
            if (!bill.IsSplitConfirmed || string.IsNullOrWhiteSpace(bill.AttachmentFileName))
            {
                throw new InvalidOperationException(
                    $"The {bill.UtilityType} bill ({bill.BillPeriod}) must be confirmed with an attached copy before generating a statement.");
            }
        }

        long previousBalanceCentavos = 0L;
        foreach (var prior in priorCharges)
            previousBalanceCentavos = checked(previousBalanceCentavos + GetRemainingCentavos(prior));

        long currentChargesCentavos = 0L;
        long paymentsReceivedCentavos = 0L;
        foreach (var current in currentPeriodCharges)
        {
            currentChargesCentavos = checked(currentChargesCentavos + current.AmountCentavos);
            paymentsReceivedCentavos = checked(paymentsReceivedCentavos + GetPaidCentavos(current));
        }

        long totalDueCentavos = Math.Max(
            0L,
            checked(previousBalanceCentavos + currentChargesCentavos - paymentsReceivedCentavos));

        DateOnly dueDate;
        if (currentPeriodCharges.Count > 0)
        {
            dueDate = currentPeriodCharges.Max(c => c.DueDate);
        }
        else if (periodMonthStart.HasValue)
        {
            dueDate = new DateOnly(
                periodMonthStart.Value.Year,
                periodMonthStart.Value.Month,
                Math.Clamp(tenant.Room.DueDay, 1, 28));
        }
        else
        {
            dueDate = today.AddDays(7);
        }

        var statementNumber = GenerateUniqueStatementNumber(
            periodMonthStart ?? today,
            tenant.Room.RoomNumber,
            tenant.RoomId);

        var statement = new BillingStatement
        {
            TenantId = tenant.Id,
            RoomId = tenant.RoomId,
            StatementNumber = statementNumber,
            BillingPeriod = period,
            DueDate = dueDate,
            IssuedDate = today,
            PreviousBalanceCentavos = previousBalanceCentavos,
            CurrentChargesCentavos = currentChargesCentavos,
            PaymentsReceivedCentavos = paymentsReceivedCentavos,
            TotalDueCentavos = totalDueCentavos,
            GeneratedByUserId = currentUserId,
            GeneratedAtUtc = DateTime.UtcNow
        };

        _db.BillingStatements.Add(statement);
        _db.SaveChanges();
        tx.Commit();

        return statement.Id;
    }

    private string GenerateUniqueStatementNumber(DateOnly periodDate, string roomNumber, int roomId)
    {
        var roomCode = ExtractRoomCode(roomNumber, roomId);
        var baseNumber = Truncate($"UL-{periodDate.ToString("yyMM", Invariant)}-R{roomCode}", 44);

        var candidate = baseNumber;
        int suffix = 2;
        while (_db.BillingStatements.AsNoTracking().Any(s => s.StatementNumber == candidate))
        {
            candidate = $"{baseNumber}-{suffix}";
            suffix++;
        }

        return Truncate(candidate, 50);
    }

    private string GetCurrentLandlordId()
    {
        var landlordId = _httpContextAccessor.HttpContext?.User.FindFirstValue(AppClaimTypes.LandlordId);
        if (string.IsNullOrWhiteSpace(landlordId))
            throw new UnauthorizedAccessException("Authenticated user is missing the landlord_id claim.");

        return landlordId;
    }

    private string GetCurrentUserId()
    {
        var userId = _httpContextAccessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
            throw new UnauthorizedAccessException("Authenticated user is missing the user identifier claim.");

        return userId;
    }

    private static DateOnly? TryParsePeriodMonth(string period)
    {
        var trimmed = period.Trim();
        if (DateTime.TryParseExact(trimmed, PeriodMonthFormats, Invariant, DateTimeStyles.None, out var parsed))
            return new DateOnly(parsed.Year, parsed.Month, 1);

        return null;
    }

    private static bool BelongsToStatementPeriod(Charge charge, string statementPeriod, DateOnly? periodMonthStart)
    {
        if (string.Equals(charge.BillingPeriod.Trim(), statementPeriod.Trim(), StringComparison.OrdinalIgnoreCase))
            return true;

        if (!periodMonthStart.HasValue)
            return false;

        var target = periodMonthStart.Value;
        var chargeMonth = TryParsePeriodMonth(charge.BillingPeriod);
        if (chargeMonth.HasValue)
            return chargeMonth.Value.Year == target.Year && chargeMonth.Value.Month == target.Month;

        if (charge.UtilityBillId.HasValue)
            return charge.DueDate.Year == target.Year && charge.DueDate.Month == target.Month;

        return false;
    }

    private static long GetPaidCentavos(Charge charge) =>
        charge.PaymentAllocations.Sum(a => a.AmountCentavos);

    private static long GetRemainingCentavos(Charge charge) =>
        Math.Max(0L, charge.AmountCentavos - GetPaidCentavos(charge));

    private static string ExtractRoomCode(string roomNumber, int fallbackRoomId)
    {
        var digits = new string(roomNumber.Where(char.IsDigit).ToArray());
        if (digits.Length > 0)
            return digits.Length == 1 ? $"0{digits}" : digits;

        var alnum = new string(roomNumber.Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
        if (alnum.Length > 0)
            return Truncate(alnum, 8);

        return fallbackRoomId.ToString("D2", Invariant);
    }

    private static string FormatPeso(long centavos)
    {
        decimal pesos = centavos / 100m;
        return $"₱{pesos.ToString("N2", Invariant)}";
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];
}
