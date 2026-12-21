using System.Globalization;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using UpaLog.Web.Data;
using UpaLog.Web.Models;
using UpaLog.Web.Models.Entities;

namespace UpaLog.Web.Services;

public class EfRoomService : IRoomService
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
    private static readonly string[] AvatarClasses = ["av1", "av2", "av3", "av4"];

    private readonly AppDbContext _db;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public EfRoomService(AppDbContext db, IHttpContextAccessor httpContextAccessor)
    {
        _db = db;
        _httpContextAccessor = httpContextAccessor;
    }

    public RoomsViewModel List(string? query, string? filter)
    {
        var landlordId = GetCurrentLandlordId();
        var today = DateOnly.FromDateTime(DateTime.Today);
        var normalizedFilter = (filter ?? "all").Trim().ToLowerInvariant();
        if (normalizedFilter is not ("all" or "occupied" or "vacant" or "overdue"))
            normalizedFilter = "all";

        var trimmedQuery = query?.Trim() ?? "";

        var rooms = _db.Rooms
            .AsNoTracking()
            .Where(r => r.Property.LandlordId == landlordId)
            .Include(r => r.Tenants.Where(t => t.IsActive))
            .Include(r => r.Charges)
                .ThenInclude(c => c.PaymentAllocations)
            .OrderBy(r => r.Id)
            .ToList();

        var evaluated = new List<(Room Room, Tenant? ActiveTenant, RoomRow Row, bool IsOverdue)>(rooms.Count);

        foreach (var room in rooms)
        {
            var activeTenant = room.IsOccupied
                ? room.Tenants.FirstOrDefault(t => t.IsActive)
                : null;

            if (activeTenant is null)
            {
                evaluated.Add((room, null, new RoomRow
                {
                    Id = room.Id,
                    Number = room.RoomNumber,
                    Tenant = "Vacant",
                    Initials = "—",
                    AvatarClass = "av-vac",
                    Contact = "—",
                    Rent = FormatPeso(room.MonthlyRentCentavos),
                    DueText = "—",
                    Status = "b-vac",
                    StatusText = "Vacant",
                    Balance = "—",
                    RowClass = ""
                }, false));
                continue;
            }

            var tenantCharges = room.Charges
                .Where(c => c.TenantId == activeTenant.Id)
                .ToList();

            var (balanceCentavos, statusClass, statusText, rowClass) =
                EvaluateRoomStatus(tenantCharges, today);

            var row = new RoomRow
            {
                Id = room.Id,
                Number = room.RoomNumber,
                Tenant = activeTenant.FullName,
                Initials = GetInitials(activeTenant.FullName),
                AvatarClass = GetAvatarClass(room.Id),
                Contact = activeTenant.ContactNumber,
                Rent = FormatPeso(room.MonthlyRentCentavos),
                DueText = $"Every {FormatOrdinal(room.DueDay)}",
                Status = statusClass,
                StatusText = statusText,
                Balance = FormatPeso(balanceCentavos),
                RowClass = rowClass
            };

            evaluated.Add((room, activeTenant, row, statusClass == "b-late"));
        }

        var totalCount = evaluated.Count;
        var occupiedCount = evaluated.Count(x => x.ActiveTenant is not null);
        var vacantCount = totalCount - occupiedCount;
        var overdueCount = evaluated.Count(x => x.IsOverdue);

        var filtered = evaluated.AsEnumerable();

        filtered = normalizedFilter switch
        {
            "occupied" => filtered.Where(x => x.ActiveTenant is not null),
            "vacant" => filtered.Where(x => x.ActiveTenant is null),
            "overdue" => filtered.Where(x => x.IsOverdue),
            _ => filtered
        };

        if (!string.IsNullOrEmpty(trimmedQuery))
        {
            filtered = filtered.Where(x =>
                x.Row.Number.Contains(trimmedQuery, StringComparison.OrdinalIgnoreCase) ||
                x.Row.Tenant.Contains(trimmedQuery, StringComparison.OrdinalIgnoreCase));
        }

        var querySuffix = string.IsNullOrEmpty(trimmedQuery)
            ? ""
            : $"&q={Uri.EscapeDataString(trimmedQuery)}";

        return new RoomsViewModel
        {
            Summary = $"{totalCount} {(totalCount == 1 ? "room" : "rooms")} · {occupiedCount} occupied · {vacantCount} vacant",
            Query = trimmedQuery,
            Filters = new List<FilterChip>
            {
                new() { Label = "All", Count = totalCount, Url = $"?filter=all{querySuffix}", Class = normalizedFilter == "all" ? "active" : "" },
                new() { Label = "Occupied", Count = occupiedCount, Url = $"?filter=occupied{querySuffix}", Class = normalizedFilter == "occupied" ? "active" : "" },
                new() { Label = "Vacant", Count = vacantCount, Url = $"?filter=vacant{querySuffix}", Class = normalizedFilter == "vacant" ? "active" : "" },
                new() { Label = "Overdue", Count = overdueCount, Url = $"?filter=overdue{querySuffix}", Class = normalizedFilter == "overdue" ? "active" : "" }
            },
            Rooms = filtered.Select(x => x.Row).ToList()
        };
    }

    public RoomDetailViewModel? Get(int id)
    {
        var landlordId = GetCurrentLandlordId();
        var today = DateOnly.FromDateTime(DateTime.Today);

        var room = _db.Rooms
            .AsNoTracking()
            .Where(r => r.Id == id && r.Property.LandlordId == landlordId)
            .Include(r => r.Property)
            .Include(r => r.Tenants)
            .Include(r => r.Charges)
                .ThenInclude(c => c.PaymentAllocations)
            .FirstOrDefault();

        if (room is null)
            return null;

        var activeTenant = room.IsOccupied
            ? room.Tenants.FirstOrDefault(t => t.IsActive)
            : null;

        if (activeTenant is null)
        {
            var historicalPayments = _db.Payments
                .AsNoTracking()
                .Where(p => p.RoomId == room.Id && p.Room.Property.LandlordId == landlordId)
                .Include(p => p.Tenant)
                .Include(p => p.RecordedByUser)
                .OrderByDescending(p => p.PaymentDate)
                .ThenByDescending(p => p.Id)
                .ToList();

            return new RoomDetailViewModel
            {
                Id = room.Id,
                Number = room.RoomNumber,
                Tenant = "Vacant",
                Initials = "—",
                Contact = "—",
                MoveIn = "—",
                Rent = FormatPeso(room.MonthlyRentCentavos),
                DueDay = $"Every {FormatOrdinal(room.DueDay)} of the month",
                Advance = FormatPeso(0),
                Deposit = FormatPeso(0),
                Balance = FormatPeso(0),
                Status = "b-vac",
                StatusText = "Vacant",
                PaymentDate = today.ToString("yyyy-MM-dd", Invariant),
                ReminderText = "",
                Charges = new List<ChargeRow>(),
                Payments = historicalPayments.Select(p => MapPaymentRow(p, room.RoomNumber)).ToList()
            };
        }

        var tenantCharges = room.Charges
            .Where(c => c.TenantId == activeTenant.Id)
            .OrderByDescending(c => c.DueDate)
            .ThenByDescending(c => c.Id)
            .ToList();

        var (balanceCentavos, statusClass, statusText, _) = EvaluateRoomStatus(tenantCharges, today);

        var tenantPayments = _db.Payments
            .AsNoTracking()
            .Where(p => p.RoomId == room.Id && p.TenantId == activeTenant.Id && p.Room.Property.LandlordId == landlordId)
            .Include(p => p.Tenant)
            .Include(p => p.RecordedByUser)
            .OrderByDescending(p => p.PaymentDate)
            .ThenByDescending(p => p.Id)
            .ToList();

        return new RoomDetailViewModel
        {
            Id = room.Id,
            Number = room.RoomNumber,
            Tenant = activeTenant.FullName,
            Initials = GetInitials(activeTenant.FullName),
            Contact = activeTenant.ContactNumber,
            MoveIn = activeTenant.MoveInDate.ToString("MMM d, yyyy", Invariant),
            Rent = FormatPeso(room.MonthlyRentCentavos),
            DueDay = $"Every {FormatOrdinal(room.DueDay)} of the month",
            Advance = FormatPeso(activeTenant.AdvanceCentavos),
            Deposit = FormatPeso(activeTenant.DepositCentavos),
            Balance = FormatPeso(balanceCentavos),
            Status = statusClass,
            StatusText = statusText,
            PaymentDate = today.ToString("yyyy-MM-dd", Invariant),
            ReminderText = BuildReminderText(activeTenant.FullName, room.RoomNumber, room.Property.Name, balanceCentavos, tenantCharges),
            Charges = tenantCharges.Select(c => MapChargeRow(c, today)).ToList(),
            Payments = tenantPayments.Select(p => MapPaymentRow(p, room.RoomNumber)).ToList()
        };
    }

    public void Create(NewRoomInput input)
    {
        var landlordId = GetCurrentLandlordId();

        var roomNumber = input.RoomNumber?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(roomNumber))
            throw new ArgumentException("Room number is required.", nameof(input));

        if (input.MonthlyRent < 0)
            throw new ArgumentOutOfRangeException(nameof(input), "Monthly rent cannot be negative.");

        if (input.DueDay < 1 || input.DueDay > 28)
            throw new ArgumentOutOfRangeException(nameof(input), "Due day must be between 1 and 28.");

        var rentCentavos = ToCentavos(input.MonthlyRent);

        var property = _db.Properties.FirstOrDefault(p => p.LandlordId == landlordId);
        if (property is null)
        {
            property = new Property
            {
                LandlordId = landlordId,
                Name = "My Boarding House",
                Address = "Address not set"
            };
            _db.Properties.Add(property);
        }

        var room = new Room
        {
            Property = property,
            RoomNumber = roomNumber,
            MonthlyRentCentavos = rentCentavos,
            DueDay = input.DueDay,
            IsOccupied = false
        };

        _db.Rooms.Add(room);
        _db.SaveChanges();
    }

    public void RecordPayment(PaymentInput input)
    {
        var landlordId = GetCurrentLandlordId();
        var currentUserId = GetCurrentUserId();

        var amountCentavos = ToCentavos(input.Amount);
        if (amountCentavos <= 0)
            throw new ArgumentOutOfRangeException(nameof(input), "Payment amount must be greater than zero.");

        using var tx = _db.Database.BeginTransaction();

        var room = _db.Rooms
            .Where(r => r.Id == input.RoomId && r.Property.LandlordId == landlordId)
            .Include(r => r.Tenants.Where(t => t.IsActive))
            .Include(r => r.Charges)
                .ThenInclude(c => c.PaymentAllocations)
            .FirstOrDefault();

        if (room is null)
            throw new InvalidOperationException($"Room {input.RoomId} was not found.");

        var activeTenant = room.IsOccupied
            ? room.Tenants.FirstOrDefault(t => t.IsActive)
            : null;

        if (activeTenant is null)
            throw new InvalidOperationException($"Room {room.RoomNumber} does not have an active tenant.");

        var paymentDate = input.Date == default
            ? DateOnly.FromDateTime(DateTime.Today)
            : input.Date;

        var payment = new Payment
        {
            RoomId = room.Id,
            TenantId = activeTenant.Id,
            RecordedByUserId = currentUserId,
            AmountCentavos = amountCentavos,
            PaymentDate = paymentDate,
            Method = string.IsNullOrWhiteSpace(input.Method) ? "Cash" : input.Method.Trim(),
            ReferenceNumber = string.IsNullOrWhiteSpace(input.Reference) ? null : input.Reference.Trim()
        };

        _db.Payments.Add(payment);

        // Apply payment FIFO: oldest unpaid charge first (DueDate ASC, Id ASC).
        var unpaidCharges = room.Charges
            .Where(c => c.TenantId == activeTenant.Id)
            .Select(c => new
            {
                Charge = c,
                RemainingCentavos = GetRemainingCentavos(c)
            })
            .Where(x => x.RemainingCentavos > 0)
            .OrderBy(x => x.Charge.DueDate)
            .ThenBy(x => x.Charge.Id)
            .ToList();

        long unallocatedCentavos = amountCentavos;
        foreach (var item in unpaidCharges)
        {
            if (unallocatedCentavos <= 0)
                break;

            long allocateCentavos = Math.Min(unallocatedCentavos, item.RemainingCentavos);
            payment.Allocations.Add(new PaymentAllocation
            {
                Payment = payment,
                ChargeId = item.Charge.Id,
                AmountCentavos = allocateCentavos
            });

            unallocatedCentavos -= allocateCentavos;
        }

        _db.SaveChanges();
        tx.Commit();
    }

    public MoveOutViewModel? GetMoveOut(int id)
    {
        var landlordId = GetCurrentLandlordId();
        var today = DateOnly.FromDateTime(DateTime.Today);

        var room = _db.Rooms
            .AsNoTracking()
            .Where(r => r.Id == id && r.Property.LandlordId == landlordId)
            .Include(r => r.Tenants.Where(t => t.IsActive))
            .Include(r => r.Charges)
                .ThenInclude(c => c.PaymentAllocations)
            .FirstOrDefault();

        var activeTenant = room is not null && room.IsOccupied
            ? room.Tenants.FirstOrDefault(t => t.IsActive)
            : null;

        if (room is null || activeTenant is null)
            return null;

        var unpaidCharges = room.Charges
            .Where(c => c.TenantId == activeTenant.Id && GetRemainingCentavos(c) > 0)
            .OrderBy(c => c.DueDate)
            .ThenBy(c => c.Id)
            .ToList();

        long unpaidTotalCentavos = unpaidCharges.Sum(GetRemainingCentavos);
        var settlement = ComputeSettlement(
            unpaidTotalCentavos,
            activeTenant.AdvanceCentavos,
            activeTenant.DepositCentavos,
            deductionsCentavos: 0);

        var unpaidDetail = unpaidCharges.Count == 0
            ? "No unpaid charges"
            : $"{unpaidCharges.Count} {(unpaidCharges.Count == 1 ? "charge" : "charges")}, oldest due {unpaidCharges[0].DueDate.ToString("MMM d", Invariant)}";

        var lines = new List<SettlementLine>
        {
            new()
            {
                Label = "Unpaid charges",
                Detail = unpaidDetail,
                Amount = FormatPeso(unpaidTotalCentavos)
            },
            new()
            {
                Label = "Advance applied",
                Detail = "Used on the oldest charges first",
                Amount = settlement.AdvanceAppliedCentavos > 0
                    ? $"−{FormatPeso(settlement.AdvanceAppliedCentavos)}"
                    : FormatPeso(0)
            },
            new()
            {
                Label = "Deposit held",
                Detail = "Paid at move-in",
                Amount = FormatPeso(activeTenant.DepositCentavos)
            },
            new()
            {
                Label = "Deposit applied to balance",
                Detail = "Remaining unpaid after the advance",
                Amount = settlement.DepositAppliedCentavos > 0
                    ? $"−{FormatPeso(settlement.DepositAppliedCentavos)}"
                    : FormatPeso(0)
            },
            new()
            {
                Label = "Deductions",
                Detail = "Repairs or damage, entered on the right",
                Amount = FormatPeso(0)
            }
        };

        return new MoveOutViewModel
        {
            RoomId = room.Id,
            Number = room.RoomNumber,
            Tenant = activeTenant.FullName,
            Initials = GetInitials(activeTenant.FullName),
            MoveInDate = activeTenant.MoveInDate.ToString("MMM d, yyyy", Invariant),
            MoveOutDate = today.ToString("yyyy-MM-dd", Invariant),
            BalanceDue = FormatPeso(unpaidTotalCentavos),
            RefundDue = FormatPeso(settlement.RefundAmountCentavos),
            Charges = unpaidCharges
                .OrderByDescending(c => c.DueDate)
                .ThenByDescending(c => c.Id)
                .Select(c => MapChargeRow(c, today))
                .ToList(),
            Lines = lines
        };
    }

    public void MoveOut(MoveOutInput input)
    {
        var landlordId = GetCurrentLandlordId();
        var currentUserId = GetCurrentUserId();

        if (input.Deductions < 0)
            throw new ArgumentOutOfRangeException(nameof(input), "Deductions cannot be negative.");

        long deductionsCentavos = ToCentavos(input.Deductions);

        using var tx = _db.Database.BeginTransaction();

        var room = _db.Rooms
            .Where(r => r.Id == input.RoomId && r.Property.LandlordId == landlordId)
            .Include(r => r.Tenants.Where(t => t.IsActive))
            .Include(r => r.Charges)
                .ThenInclude(c => c.PaymentAllocations)
            .FirstOrDefault();

        if (room is null)
            throw new InvalidOperationException($"Room {input.RoomId} was not found.");

        var activeTenant = room.IsOccupied
            ? room.Tenants.FirstOrDefault(t => t.IsActive)
            : null;

        if (activeTenant is null)
            throw new InvalidOperationException($"Room {room.RoomNumber} does not have an active tenant.");

        long unpaidTotalCentavos = room.Charges
            .Where(c => c.TenantId == activeTenant.Id)
            .Sum(GetRemainingCentavos);

        var settlement = ComputeSettlement(
            unpaidTotalCentavos,
            activeTenant.AdvanceCentavos,
            activeTenant.DepositCentavos,
            deductionsCentavos);

        var moveOutDate = input.MoveOutDate == default
            ? DateOnly.FromDateTime(DateTime.Today)
            : input.MoveOutDate;

        var moveOut = new MoveOut
        {
            TenantId = activeTenant.Id,
            RoomId = room.Id,
            MoveOutDate = moveOutDate,
            UnpaidBalanceCentavos = unpaidTotalCentavos,
            AdvanceAppliedCentavos = settlement.AdvanceAppliedCentavos,
            DepositHeldCentavos = activeTenant.DepositCentavos,
            DepositAppliedCentavos = settlement.DepositAppliedCentavos,
            DeductionsCentavos = deductionsCentavos,
            DeductionReason = string.IsNullOrWhiteSpace(input.Reason) ? null : input.Reason.Trim(),
            RefundAmountCentavos = settlement.RefundAmountCentavos,
            RemainingBalanceCentavos = settlement.RemainingBalanceCentavos,
            RefundMethod = string.IsNullOrWhiteSpace(input.RefundMethod) ? "Cash" : input.RefundMethod.Trim(),
            ProcessedByUserId = currentUserId,
            ProcessedAtUtc = DateTime.UtcNow
        };

        _db.MoveOuts.Add(moveOut);

        activeTenant.IsActive = false;
        activeTenant.MoveOutDate = moveOutDate;
        room.IsOccupied = false;

        _db.SaveChanges();
        tx.Commit();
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

    private static long ToCentavos(decimal amount) =>
        checked((long)Math.Round(amount * 100m, 0, MidpointRounding.AwayFromZero));

    private static long GetPaidCentavos(Charge charge) =>
        charge.PaymentAllocations.Sum(a => a.AmountCentavos);

    private static long GetRemainingCentavos(Charge charge) =>
        Math.Max(0L, charge.AmountCentavos - GetPaidCentavos(charge));

    private static (long AdvanceAppliedCentavos, long DepositAppliedCentavos, long RefundAmountCentavos, long RemainingBalanceCentavos)
        ComputeSettlement(long unpaidTotalCentavos, long advanceCentavos, long depositCentavos, long deductionsCentavos)
    {
        long advanceApplied = Math.Min(advanceCentavos, unpaidTotalCentavos);
        long unpaidAfterAdvance = unpaidTotalCentavos - advanceApplied;

        long depositApplied = Math.Min(depositCentavos, unpaidAfterAdvance);
        long unpaidAfterDeposit = unpaidAfterAdvance - depositApplied;
        long depositRemaining = depositCentavos - depositApplied;

        long refundAmount;
        long remainingBalance;
        if (depositRemaining >= deductionsCentavos)
        {
            refundAmount = depositRemaining - deductionsCentavos;
            remainingBalance = unpaidAfterDeposit;
        }
        else
        {
            refundAmount = 0L;
            remainingBalance = unpaidAfterDeposit + (deductionsCentavos - depositRemaining);
        }

        return (advanceApplied, depositApplied, refundAmount, remainingBalance);
    }

    private static (long BalanceCentavos, string StatusClass, string StatusText, string RowClass)
        EvaluateRoomStatus(IReadOnlyCollection<Charge> charges, DateOnly today)
    {
        var unpaid = charges
            .Select(c => new
            {
                Charge = c,
                PaidCentavos = GetPaidCentavos(c),
                RemainingCentavos = GetRemainingCentavos(c)
            })
            .Where(x => x.RemainingCentavos > 0)
            .ToList();

        long totalBalance = unpaid.Sum(x => x.RemainingCentavos);
        if (totalBalance == 0)
            return (0L, "b-paid", "Paid", "");

        var fullyUnpaidOverdue = unpaid
            .Where(x => x.Charge.DueDate < today && x.PaidCentavos == 0)
            .OrderBy(x => x.Charge.DueDate)
            .FirstOrDefault();

        if (fullyUnpaidOverdue is not null)
        {
            int daysOverdue = today.DayNumber - fullyUnpaidOverdue.Charge.DueDate.DayNumber;
            return (totalBalance, "b-late", $"Overdue · {daysOverdue} {(daysOverdue == 1 ? "day" : "days")}", "hot");
        }

        if (unpaid.Any(x => x.PaidCentavos > 0))
            return (totalBalance, "b-part", "Partial", "");

        var earliest = unpaid.OrderBy(x => x.Charge.DueDate).First().Charge;
        int daysUntil = earliest.DueDate.DayNumber - today.DayNumber;

        if (daysUntil < 0)
        {
            int daysOverdue = -daysUntil;
            return (totalBalance, "b-late", $"Overdue · {daysOverdue} {(daysOverdue == 1 ? "day" : "days")}", "hot");
        }

        if (daysUntil == 0)
            return (totalBalance, "b-soon", "Due today", "");

        if (daysUntil <= 7)
            return (totalBalance, "b-soon", $"Due in {daysUntil} {(daysUntil == 1 ? "day" : "days")}", "");

        return (totalBalance, "b-soon", $"Due {earliest.DueDate.ToString("MMM d", Invariant)}", "");
    }

    private static ChargeRow MapChargeRow(Charge charge, DateOnly today)
    {
        long paidCentavos = GetPaidCentavos(charge);
        long remainingCentavos = Math.Max(0L, charge.AmountCentavos - paidCentavos);

        string statusClass;
        string statusText;
        string rowClass = "";

        if (remainingCentavos == 0)
        {
            statusClass = "b-paid";
            statusText = "Paid";
        }
        else if (paidCentavos > 0)
        {
            statusClass = "b-part";
            statusText = "Partial";
        }
        else if (charge.DueDate < today)
        {
            int daysOverdue = today.DayNumber - charge.DueDate.DayNumber;
            statusClass = "b-late";
            statusText = $"Overdue · {daysOverdue} {(daysOverdue == 1 ? "day" : "days")}";
            rowClass = "hot";
        }
        else
        {
            int daysUntil = charge.DueDate.DayNumber - today.DayNumber;
            statusClass = "b-soon";
            statusText = daysUntil == 0
                ? "Due today"
                : daysUntil <= 7
                    ? $"Due in {daysUntil} {(daysUntil == 1 ? "day" : "days")}"
                    : $"Due {charge.DueDate.ToString("MMM d", Invariant)}";
        }

        return new ChargeRow
        {
            Period = charge.BillingPeriod,
            Type = charge.ChargeType,
            Amount = FormatPeso(charge.AmountCentavos),
            Paid = FormatPeso(paidCentavos),
            Due = charge.DueDate.ToString("MMM d", Invariant),
            Status = statusClass,
            StatusText = statusText,
            RowClass = rowClass
        };
    }

    private static PaymentRow MapPaymentRow(Payment payment, string roomNumber)
    {
        return new PaymentRow
        {
            Id = payment.Id,
            RoomId = payment.RoomId,
            Room = roomNumber,
            Tenant = payment.Tenant?.FullName ?? "—",
            Date = payment.PaymentDate.ToString("MMM d, yyyy", Invariant),
            Amount = FormatPeso(payment.AmountCentavos),
            Method = payment.Method,
            Reference = string.IsNullOrWhiteSpace(payment.ReferenceNumber) ? "—" : payment.ReferenceNumber,
            RecordedBy = string.IsNullOrWhiteSpace(payment.RecordedByUser?.FullName)
                ? "—"
                : payment.RecordedByUser.FullName
        };
    }

    private static string BuildReminderText(
        string tenantFullName,
        string roomNumber,
        string propertyName,
        long balanceCentavos,
        IReadOnlyCollection<Charge> charges)
    {
        var firstName = tenantFullName.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? tenantFullName;

        if (balanceCentavos <= 0)
            return $"Hi {firstName}, thank you! Your account for {roomNumber} is currently settled with no remaining balance. - {propertyName}";

        var oldestUnpaid = charges
            .Where(c => GetRemainingCentavos(c) > 0)
            .OrderBy(c => c.DueDate)
            .ThenBy(c => c.Id)
            .FirstOrDefault();

        if (oldestUnpaid is null)
            return $"Hi {firstName}, a friendly reminder that your balance for {roomNumber} is {FormatPeso(balanceCentavos)}. Please settle it when you can. Thank you! - {propertyName}";

        return $"Hi {firstName}, a friendly reminder that your balance for {roomNumber} is {FormatPeso(balanceCentavos)}, which includes {oldestUnpaid.BillingPeriod} {oldestUnpaid.ChargeType.ToLowerInvariant()} due on {oldestUnpaid.DueDate.ToString("MMM d", Invariant)}. Please settle it when you can. Thank you! - {propertyName}";
    }

    private static string FormatPeso(long centavos)
    {
        decimal pesos = centavos / 100m;
        return $"₱{pesos.ToString("N2", Invariant)}";
    }

    private static string FormatOrdinal(int day)
    {
        if (day is >= 11 and <= 13)
            return $"{day}th";

        return (day % 10) switch
        {
            1 => $"{day}st",
            2 => $"{day}nd",
            3 => $"{day}rd",
            _ => $"{day}th"
        };
    }

    private static string GetInitials(string fullName)
    {
        var parts = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
            return "—";
        if (parts.Length == 1)
            return parts[0][..1].ToUpperInvariant();

        return $"{char.ToUpperInvariant(parts[0][0])}{char.ToUpperInvariant(parts[^1][0])}";
    }

    private static string GetAvatarClass(int roomId) =>
        AvatarClasses[Math.Abs(roomId - 1) % AvatarClasses.Length];
}
