using System.Globalization;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using UpaLog.Web.Data;
using UpaLog.Web.Models;
using UpaLog.Web.Models.Entities;

namespace UpaLog.Web.Services;

public class EfUtilityService : IUtilityService
{
    private const long MaxAttachmentBytes = 5L * 1024L * 1024L;

    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".pdf"
    };

    private readonly AppDbContext _db;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IWebHostEnvironment _env;

    public EfUtilityService(
        AppDbContext db,
        IHttpContextAccessor httpContextAccessor,
        IWebHostEnvironment env)
    {
        _db = db;
        _httpContextAccessor = httpContextAccessor;
        _env = env;
    }

    public UtilitiesViewModel Get()
    {
        var landlordId = GetCurrentLandlordId();
        var today = DateOnly.FromDateTime(DateTime.Today);

        var pendingBill = _db.UtilityBills
            .AsNoTracking()
            .Where(b => b.Property.LandlordId == landlordId && !b.IsSplitConfirmed)
            .Include(b => b.MeterReadings)
            .OrderBy(b => b.DueDate)
            .ThenBy(b => b.Id)
            .FirstOrDefault();

        var recentBills = _db.UtilityBills
            .AsNoTracking()
            .Where(b => b.Property.LandlordId == landlordId && b.IsSplitConfirmed)
            .OrderByDescending(b => b.ConfirmedAtUtc)
            .ThenByDescending(b => b.DueDate)
            .ThenByDescending(b => b.Id)
            .Take(10)
            .ToList();

        var latestConfirmed = recentBills.FirstOrDefault();
        var activeUtilityType = pendingBill?.UtilityType
            ?? latestConfirmed?.UtilityType
            ?? "Electricity";
        var activeUnit = pendingBill?.Unit
            ?? latestConfirmed?.Unit
            ?? ResolveUnit(activeUtilityType);

        var occupiedRooms = _db.Rooms
            .AsNoTracking()
            .Where(r => r.Property.LandlordId == landlordId && !r.IsArchived && r.IsOccupied)
            .Include(r => r.Tenants.Where(t => t.IsActive))
            .OrderBy(r => r.Id)
            .ToList()
            .Select(r => new { Room = r, ActiveTenant = r.Tenants.FirstOrDefault(t => t.IsActive) })
            .Where(x => x.ActiveTenant is not null)
            .ToList();

        var occupiedRoomIds = occupiedRooms.Select(x => x.Room.Id).ToList();
        var latestReadingsByRoom = GetLatestConfirmedReadingsByRoom(landlordId, activeUtilityType, occupiedRoomIds);
        var pendingReadingsByRoom = pendingBill?.MeterReadings.ToDictionary(m => m.RoomId)
            ?? new Dictionary<int, MeterReading>();

        var readingRows = new List<ReadingRow>(occupiedRooms.Count);
        decimal totalUsed = 0m;
        long totalShareCentavos = 0L;

        foreach (var item in occupiedRooms)
        {
            if (pendingReadingsByRoom.TryGetValue(item.Room.Id, out var draftReading))
            {
                totalUsed += draftReading.Consumption;
                totalShareCentavos += draftReading.ShareCentavos;

                readingRows.Add(new ReadingRow
                {
                    RoomId = item.Room.Id,
                    Room = item.Room.RoomNumber,
                    Tenant = item.ActiveTenant!.FullName,
                    Previous = FormatReading(draftReading.PreviousReading),
                    Current = FormatInputReading(draftReading.CurrentReading),
                    Used = FormatReading(draftReading.Consumption),
                    Share = FormatPeso(draftReading.ShareCentavos)
                });
            }
            else
            {
                decimal previous = latestReadingsByRoom.GetValueOrDefault(item.Room.Id, 0m);
                readingRows.Add(new ReadingRow
                {
                    RoomId = item.Room.Id,
                    Room = item.Room.RoomNumber,
                    Tenant = item.ActiveTenant!.FullName,
                    Previous = FormatReading(previous),
                    Current = "",
                    Used = "0",
                    Share = FormatPeso(0)
                });
            }
        }

        var recentRows = recentBills.Select(b => new BillRow
        {
            Utility = $"{b.UtilityType} · {FormatBillMonth(b)}",
            Provider = b.Provider,
            Period = b.BillPeriod,
            Total = FormatPeso(b.TotalAmountCentavos),
            Status = "b-paid",
            StatusText = "Split confirmed",
            FileName = string.IsNullOrWhiteSpace(b.AttachmentFileName) ? "—" : b.AttachmentFileName
        }).ToList();

        if (pendingBill is not null)
        {
            return new UtilitiesViewModel
            {
                BillUtility = pendingBill.UtilityType,
                Provider = pendingBill.Provider,
                AccountNumber = pendingBill.AccountNumber,
                BillNumber = pendingBill.BillNumber,
                BillPeriod = pendingBill.BillPeriod,
                BillTotal = FormatPlainPeso(pendingBill.TotalAmountCentavos),
                DueDate = pendingBill.DueDate.ToString("yyyy-MM-dd", Invariant),
                AttachedFile = string.IsNullOrWhiteSpace(pendingBill.AttachmentFileName)
                    ? "No file attached"
                    : pendingBill.AttachmentFileName,
                AttachedSize = FormatFileSize(pendingBill.AttachmentSizeBytes),
                UsedUnit = activeUnit,
                TotalUsed = FormatReading(totalUsed),
                TotalShare = FormatPeso(totalShareCentavos),
                Readings = readingRows,
                Recent = recentRows
            };
        }

        return new UtilitiesViewModel
        {
            BillUtility = activeUtilityType,
            Provider = latestConfirmed?.Provider ?? "Meralco",
            AccountNumber = latestConfirmed?.AccountNumber ?? "",
            BillNumber = "",
            BillPeriod = "",
            BillTotal = "0.00",
            DueDate = today.ToString("yyyy-MM-dd", Invariant),
            AttachedFile = "No file attached",
            AttachedSize = "Required before confirming",
            UsedUnit = activeUnit,
            TotalUsed = "0",
            TotalShare = FormatPeso(0),
            Readings = readingRows,
            Recent = recentRows
        };
    }

    public void ConfirmSplit(BillInput bill, IDictionary<int, decimal> readings)
    {
        ArgumentNullException.ThrowIfNull(bill);
        ArgumentNullException.ThrowIfNull(readings);

        var landlordId = GetCurrentLandlordId();
        var currentUserId = GetCurrentUserId();

        var utilityType = bill.Utility?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(utilityType))
            throw new ArgumentException("Utility type is required.", nameof(bill));

        var provider = bill.Provider?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(provider))
            throw new ArgumentException("Provider is required.", nameof(bill));

        var billPeriod = bill.BillPeriod?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(billPeriod))
            throw new ArgumentException("Billing period is required.", nameof(bill));

        var accountNumber = bill.AccountNumber?.Trim() ?? "";
        var billNumber = bill.BillNumber?.Trim() ?? "";

        if (bill.BillTotal < 0m)
            throw new ArgumentOutOfRangeException(nameof(bill), "Bill total cannot be negative.");

        long totalAmountCentavos = ToCentavos(bill.BillTotal);
        var dueDate = bill.DueDate == default
            ? DateOnly.FromDateTime(DateTime.Today)
            : bill.DueDate;
        var unit = ResolveUnit(utilityType);

        if (bill.BillFile is not null)
            ValidateAttachment(bill.BillFile);

        string? savedAttachmentPath = null;

        try
        {
            using var tx = _db.Database.BeginTransaction();

            var property = _db.Properties
                .Where(p => p.LandlordId == landlordId)
                .OrderBy(p => p.Id)
                .FirstOrDefault();

            if (property is null)
                throw new InvalidOperationException("No property found for the authenticated landlord.");

            var pendingBill = _db.UtilityBills
                .Where(b => b.PropertyId == property.Id && b.Property.LandlordId == landlordId && !b.IsSplitConfirmed)
                .Include(b => b.MeterReadings)
                .OrderBy(b => b.DueDate)
                .ThenBy(b => b.Id)
                .ToList()
                .FirstOrDefault(b => string.Equals(b.UtilityType, utilityType, StringComparison.OrdinalIgnoreCase));

            // FR-16: refuse to confirm without an attached copy of the provider's bill.
            if (bill.BillFile is null && string.IsNullOrWhiteSpace(pendingBill?.AttachmentFileName))
                throw new InvalidOperationException("A copy of the provider's bill must be attached before confirming the split.");

            var occupiedRooms = _db.Rooms
                .Where(r => r.PropertyId == property.Id && r.Property.LandlordId == landlordId && !r.IsArchived && r.IsOccupied)
                .Include(r => r.Tenants.Where(t => t.IsActive))
                .OrderBy(r => r.Id)
                .ToList()
                .Select(r => new { Room = r, ActiveTenant = r.Tenants.FirstOrDefault(t => t.IsActive) })
                .Where(x => x.ActiveTenant is not null)
                .ToList();

            if (occupiedRooms.Count == 0)
                throw new InvalidOperationException("There are no occupied rooms with active tenants to split the utility bill across.");

            var occupiedRoomIdSet = occupiedRooms.Select(x => x.Room.Id).ToHashSet();

            foreach (var submittedRoomId in readings.Keys)
            {
                if (!occupiedRoomIdSet.Contains(submittedRoomId))
                    throw new InvalidOperationException($"Room {submittedRoomId} is not an occupied room under your property.");
            }

            var latestReadingsByRoom = GetLatestConfirmedReadingsByRoom(
                landlordId,
                utilityType,
                occupiedRoomIdSet.ToList());

            var pendingReadingsByRoom = pendingBill?.MeterReadings.ToDictionary(m => m.RoomId)
                ?? new Dictionary<int, MeterReading>();

            var evaluatedReadings = new List<EvaluatedRoomReading>(occupiedRooms.Count);
            decimal totalConsumption = 0m;

            foreach (var item in occupiedRooms)
            {
                if (!readings.TryGetValue(item.Room.Id, out var rawCurrent))
                    throw new ArgumentException($"Current meter reading is required for {item.Room.RoomNumber}.", nameof(readings));

                decimal previousReading = pendingReadingsByRoom.TryGetValue(item.Room.Id, out var existingDraft)
                    ? existingDraft.PreviousReading
                    : latestReadingsByRoom.GetValueOrDefault(item.Room.Id, 0m);

                decimal currentReading = Math.Round(rawCurrent, 2, MidpointRounding.AwayFromZero);

                if (currentReading < previousReading)
                {
                    throw new ArgumentException(
                        $"Current meter reading ({FormatReading(currentReading)}) for {item.Room.RoomNumber} cannot be less than the previous reading ({FormatReading(previousReading)}).",
                        nameof(readings));
                }

                decimal consumption = currentReading - previousReading;
                long consumptionWeight = checked((long)Math.Round(consumption * 100m, 0, MidpointRounding.AwayFromZero));

                totalConsumption += consumption;

                evaluatedReadings.Add(new EvaluatedRoomReading(
                    item.Room,
                    item.ActiveTenant!,
                    previousReading,
                    currentReading,
                    consumption,
                    consumptionWeight));
            }

            var sharesByRoomId = ComputeCentavoShares(totalAmountCentavos, evaluatedReadings);
            var nowUtc = DateTime.UtcNow;

            string? attachmentFileName = pendingBill?.AttachmentFileName;
            string? attachmentFilePath = pendingBill?.AttachmentFilePath;
            long? attachmentSizeBytes = pendingBill?.AttachmentSizeBytes;

            if (bill.BillFile is not null)
            {
                (attachmentFileName, attachmentFilePath, attachmentSizeBytes) = SaveAttachment(bill.BillFile);
                savedAttachmentPath = attachmentFilePath;
            }

            UtilityBill targetBill;
            if (pendingBill is not null)
            {
                targetBill = pendingBill;
            }
            else
            {
                targetBill = new UtilityBill
                {
                    PropertyId = property.Id,
                    CreatedByUserId = currentUserId,
                    CreatedAtUtc = nowUtc
                };
                _db.UtilityBills.Add(targetBill);
            }

            targetBill.UtilityType = utilityType;
            targetBill.Provider = provider;
            targetBill.AccountNumber = accountNumber;
            targetBill.BillNumber = billNumber;
            targetBill.BillPeriod = billPeriod;
            targetBill.TotalAmountCentavos = totalAmountCentavos;
            targetBill.DueDate = dueDate;
            targetBill.Unit = unit;
            targetBill.AttachmentFileName = attachmentFileName;
            targetBill.AttachmentFilePath = attachmentFilePath;
            targetBill.AttachmentSizeBytes = attachmentSizeBytes;
            targetBill.IsSplitConfirmed = true;
            targetBill.ConfirmedAtUtc = nowUtc;

            // Remove any stale draft readings for rooms that are no longer occupied.
            if (pendingBill is not null)
            {
                var staleReadings = pendingBill.MeterReadings
                    .Where(m => !occupiedRoomIdSet.Contains(m.RoomId))
                    .ToList();

                if (staleReadings.Count > 0)
                    _db.MeterReadings.RemoveRange(staleReadings);
            }

            string chargeBillingPeriod = Truncate(billPeriod, 50);

            foreach (var entry in evaluatedReadings)
            {
                long shareCentavos = sharesByRoomId[entry.Room.Id];

                if (pendingReadingsByRoom.TryGetValue(entry.Room.Id, out var existingReading))
                {
                    existingReading.PreviousReading = entry.PreviousReading;
                    existingReading.CurrentReading = entry.CurrentReading;
                    existingReading.Consumption = entry.Consumption;
                    existingReading.ShareCentavos = shareCentavos;
                    existingReading.RecordedAtUtc = nowUtc;
                }
                else
                {
                    targetBill.MeterReadings.Add(new MeterReading
                    {
                        RoomId = entry.Room.Id,
                        UtilityBill = targetBill,
                        PreviousReading = entry.PreviousReading,
                        CurrentReading = entry.CurrentReading,
                        Consumption = entry.Consumption,
                        ShareCentavos = shareCentavos,
                        RecordedAtUtc = nowUtc
                    });
                }

                if (shareCentavos > 0L)
                {
                    _db.Charges.Add(new Charge
                    {
                        RoomId = entry.Room.Id,
                        TenantId = entry.ActiveTenant.Id,
                        UtilityBill = targetBill,
                        ChargeType = utilityType,
                        BillingPeriod = chargeBillingPeriod,
                        Description = BuildChargeDescription(
                            entry.Consumption,
                            totalConsumption,
                            unit,
                            totalAmountCentavos,
                            evaluatedReadings.Count),
                        AmountCentavos = shareCentavos,
                        DueDate = dueDate,
                        CreatedAtUtc = nowUtc
                    });
                }
            }

            _db.SaveChanges();
            tx.Commit();
        }
        catch
        {
            TryDeleteFile(savedAttachmentPath);
            throw;
        }
    }

    private Dictionary<int, decimal> GetLatestConfirmedReadingsByRoom(
        string landlordId,
        string utilityType,
        IReadOnlyCollection<int> roomIds)
    {
        if (roomIds.Count == 0)
            return new Dictionary<int, decimal>();

        var rows = _db.MeterReadings
            .AsNoTracking()
            .Where(m =>
                roomIds.Contains(m.RoomId) &&
                m.UtilityBill.Property.LandlordId == landlordId &&
                m.UtilityBill.IsSplitConfirmed &&
                m.UtilityBill.UtilityType == utilityType)
            .OrderByDescending(m => m.UtilityBill.ConfirmedAtUtc)
            .ThenByDescending(m => m.Id)
            .Select(m => new { m.RoomId, m.CurrentReading })
            .ToList();

        var latest = new Dictionary<int, decimal>(roomIds.Count);
        foreach (var row in rows)
        {
            latest.TryAdd(row.RoomId, row.CurrentReading);
        }

        return latest;
    }

    /// <summary>
    /// Splits <paramref name="totalAmountCentavos"/> across occupied rooms using exact integer arithmetic
    /// (Int128) and the Largest Remainder (Hamilton) method so the sum of room shares reconciles
    /// to <paramref name="totalAmountCentavos"/> down to the exact centavo.
    /// When total consumption is zero and the bill total is positive, splits equally across occupied rooms
    /// without divide-by-zero.
    /// </summary>
    private static Dictionary<int, long> ComputeCentavoShares(
        long totalAmountCentavos,
        IReadOnlyList<EvaluatedRoomReading> entries)
    {
        var result = new Dictionary<int, long>(entries.Count);

        if (totalAmountCentavos == 0L)
        {
            foreach (var entry in entries)
                result[entry.Room.Id] = 0L;

            return result;
        }

        long totalConsumptionWeight = 0L;
        foreach (var entry in entries)
            totalConsumptionWeight = checked(totalConsumptionWeight + entry.ConsumptionWeight);

        bool useEqualFallback = totalConsumptionWeight == 0L;
        long totalWeight = useEqualFallback ? entries.Count : totalConsumptionWeight;

        var allocations = new List<(int RoomId, long Weight, long BaseShare, Int128 Remainder)>(entries.Count);
        long allocatedCentavos = 0L;

        foreach (var entry in entries)
        {
            long weight = useEqualFallback ? 1L : entry.ConsumptionWeight;
            Int128 numerator = (Int128)totalAmountCentavos * weight;
            long baseShare = (long)(numerator / totalWeight);
            Int128 remainder = numerator % totalWeight;

            allocatedCentavos = checked(allocatedCentavos + baseShare);
            allocations.Add((entry.Room.Id, weight, baseShare, remainder));
        }

        long leftoverCentavos = totalAmountCentavos - allocatedCentavos;

        var orderedForRemainder = allocations
            .OrderByDescending(a => a.Remainder)
            .ThenByDescending(a => a.Weight)
            .ThenBy(a => a.RoomId)
            .ToList();

        for (int i = 0; i < orderedForRemainder.Count; i++)
        {
            var item = orderedForRemainder[i];
            long finalShare = i < leftoverCentavos ? item.BaseShare + 1L : item.BaseShare;
            result[item.RoomId] = finalShare;
        }

        return result;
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

    private static void ValidateAttachment(IFormFile file)
    {
        if (file.Length <= 0)
            throw new ArgumentException("Attached bill file is empty.", nameof(file));

        if (file.Length > MaxAttachmentBytes)
            throw new ArgumentException("Attached bill file exceeds the 5 MB limit.", nameof(file));

        var ext = Path.GetExtension(file.FileName);
        if (string.IsNullOrWhiteSpace(ext) || !AllowedExtensions.Contains(ext))
            throw new ArgumentException("Attached bill file must be a JPG, PNG, or PDF.", nameof(file));
    }

    private (string OriginalFileName, string StoredFilePath, long SizeBytes) SaveAttachment(IFormFile file)
    {
        var originalFileName = Path.GetFileName(file.FileName);
        var ext = Path.GetExtension(originalFileName).ToLowerInvariant();
        var uploadsDir = Path.Combine(_env.ContentRootPath, "App_Data", "uploads", "bills");
        Directory.CreateDirectory(uploadsDir);

        var storedFileName = $"{Guid.NewGuid():N}{ext}";
        var storedPath = Path.Combine(uploadsDir, storedFileName);

        using var stream = new FileStream(storedPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        file.CopyTo(stream);

        return (Truncate(originalFileName, 255), Truncate(storedPath, 500), file.Length);
    }

    private static void TryDeleteFile(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return;

        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch
        {
            // Best-effort cleanup of newly uploaded file after a failed transaction.
        }
    }

    private static long ToCentavos(decimal amount) =>
        checked((long)Math.Round(amount * 100m, 0, MidpointRounding.AwayFromZero));

    private static string ResolveUnit(string utilityType) =>
        string.Equals(utilityType, "Water", StringComparison.OrdinalIgnoreCase) ? "m³" : "kWh";

    private static string BuildChargeDescription(
        decimal roomConsumption,
        decimal totalConsumption,
        string unit,
        long totalBillCentavos,
        int roomCount)
    {
        if (totalConsumption == 0m)
            return Truncate($"Equal split across {roomCount} occupied {(roomCount == 1 ? "room" : "rooms")} · {FormatPeso(totalBillCentavos)} bill", 300);

        return Truncate(
            $"{FormatReading(roomConsumption)} {unit} of {FormatReading(totalConsumption)} {unit} total · {FormatPeso(totalBillCentavos)} bill",
            300);
    }

    private static string FormatBillMonth(UtilityBill bill) =>
        bill.ConfirmedAtUtc.HasValue
            ? bill.ConfirmedAtUtc.Value.ToString("MMM yyyy", Invariant)
            : bill.DueDate.ToString("MMM yyyy", Invariant);

    private static string FormatPeso(long centavos)
    {
        decimal pesos = centavos / 100m;
        return $"₱{pesos.ToString("N2", Invariant)}";
    }

    private static string FormatPlainPeso(long centavos)
    {
        decimal pesos = centavos / 100m;
        return pesos.ToString("N2", Invariant);
    }

    private static string FormatReading(decimal value) =>
        value == Math.Truncate(value)
            ? Math.Truncate(value).ToString("N0", Invariant)
            : value.ToString("N2", Invariant);

    private static string FormatInputReading(decimal value) =>
        value == Math.Truncate(value)
            ? Math.Truncate(value).ToString("0", Invariant)
            : value.ToString("0.##", Invariant);

    private static string FormatFileSize(long? sizeBytes)
    {
        if (!sizeBytes.HasValue || sizeBytes.Value <= 0)
            return "Attached";

        long bytes = sizeBytes.Value;
        if (bytes < 1024L)
            return $"{bytes} B";

        if (bytes < 1024L * 1024L)
            return $"{bytes / 1024L} KB";

        decimal mb = bytes / (1024m * 1024m);
        return $"{mb.ToString("0.#", Invariant)} MB";
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];

    private sealed record EvaluatedRoomReading(
        Room Room,
        Tenant ActiveTenant,
        decimal PreviousReading,
        decimal CurrentReading,
        decimal Consumption,
        long ConsumptionWeight);
}
