using System.Globalization;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using UpaLog.Web.Data;
using UpaLog.Web.Models;
using UpaLog.Web.Models.Entities;

namespace UpaLog.Web.Services;

public class EfDashboardService : IDashboardService
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
    private static readonly string[] AvatarClasses = ["av1", "av2", "av3", "av4"];

    private readonly AppDbContext _db;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public EfDashboardService(AppDbContext db, IHttpContextAccessor httpContextAccessor)
    {
        _db = db;
        _httpContextAccessor = httpContextAccessor;
    }

    public DashboardViewModel Get()
    {
        var landlordId = GetCurrentLandlordId();
        var now = DateTime.Now;
        var today = DateOnly.FromDateTime(now.Date);
        var currentMonthStart = new DateOnly(today.Year, today.Month, 1);
        var nextMonthStart = currentMonthStart.AddMonths(1);
        var sixMonthsStart = currentMonthStart.AddMonths(-5);

        // 1. Rooms + active tenants + charges/allocations scoped strictly to landlord
        var rooms = _db.Rooms
            .AsNoTracking()
            .Where(r => r.Property.LandlordId == landlordId && !r.IsArchived)
            .Include(r => r.Tenants.Where(t => t.IsActive))
            .Include(r => r.Charges)
                .ThenInclude(c => c.PaymentAllocations)
            .OrderBy(r => r.Id)
            .ToList();

        int totalRooms = rooms.Count;
        int occupiedRooms = 0;
        long totalUnpaidCentavos = 0L;
        int roomsWithBalanceCount = 0;

        var attentionItems = new List<(int Priority, DateOnly SortDueDate, long BalanceCentavos, AttentionRow Row)>();

        foreach (var room in rooms)
        {
            var activeTenant = room.IsOccupied
                ? room.Tenants.FirstOrDefault(t => t.IsActive)
                : null;

            if (activeTenant is null)
                continue;

            occupiedRooms++;

            var tenantCharges = room.Charges
                .Where(c => c.TenantId == activeTenant.Id)
                .ToList();

            var (balanceCentavos, statusClass, statusText, priority, earliestUnpaidDue) =
                EvaluateAttentionStatus(tenantCharges, today);

            if (balanceCentavos > 0)
            {
                totalUnpaidCentavos += balanceCentavos;
                roomsWithBalanceCount++;

                attentionItems.Add((
                    priority,
                    earliestUnpaidDue,
                    balanceCentavos,
                    new AttentionRow
                    {
                        RoomId = room.Id,
                        Room = room.RoomNumber,
                        Tenant = activeTenant.FullName,
                        Initials = GetInitials(activeTenant.FullName),
                        AvatarClass = GetAvatarClass(room.Id),
                        Status = statusClass,
                        StatusText = statusText,
                        Balance = FormatPeso(balanceCentavos)
                    }));
            }
        }

        int vacantRooms = totalRooms - occupiedRooms;

        // 2. Payments in the last 6 calendar months (for trend bars + current-month collected KPI)
        var trendPayments = _db.Payments
            .AsNoTracking()
            .Where(p =>
                p.Room.Property.LandlordId == landlordId &&
                p.PaymentDate >= sixMonthsStart &&
                p.PaymentDate < nextMonthStart)
            .Select(p => new { p.PaymentDate, p.AmountCentavos })
            .ToList();

        var monthlyTotals = new Dictionary<(int Year, int Month), long>();
        foreach (var p in trendPayments)
        {
            var key = (p.PaymentDate.Year, p.PaymentDate.Month);
            monthlyTotals[key] = monthlyTotals.GetValueOrDefault(key) + p.AmountCentavos;
        }

        long collectedThisMonthCentavos = monthlyTotals.GetValueOrDefault((currentMonthStart.Year, currentMonthStart.Month));
        long expectedCentavos = collectedThisMonthCentavos + totalUnpaidCentavos;

        int collectedPct = expectedCentavos <= 0
            ? 0
            : (int)Math.Clamp((collectedThisMonthCentavos * 100L + expectedCentavos / 2L) / expectedCentavos, 0L, 100L);

        string collectedNote = expectedCentavos <= 0
            ? "No charges expected yet"
            : $"{collectedPct}% of {FormatPeso(expectedCentavos)} expected";

        // Build 6-month trend bars
        var monthSlots = new List<(DateOnly MonthStart, long AmountCentavos)>(6);
        long maxMonthlyCentavos = 0L;
        for (int offset = 0; offset < 6; offset++)
        {
            var slot = sixMonthsStart.AddMonths(offset);
            long amount = monthlyTotals.GetValueOrDefault((slot.Year, slot.Month));
            if (amount > maxMonthlyCentavos)
                maxMonthlyCentavos = amount;

            monthSlots.Add((slot, amount));
        }

        var trendBars = monthSlots.Select(slot => new TrendBar
        {
            Label = slot.MonthStart.ToString("MMM", Invariant),
            Height = maxMonthlyCentavos <= 0
                ? 0
                : (int)Math.Clamp((slot.AmountCentavos * 100L + maxMonthlyCentavos / 2L) / maxMonthlyCentavos, 0L, 100L),
            Amount = FormatPeso(slot.AmountCentavos),
            Class = slot.MonthStart == currentMonthStart ? "cur" : ""
        }).ToList();

        // 3. Pending utility bills to split
        var pendingBills = _db.UtilityBills
            .AsNoTracking()
            .Where(b => b.Property.LandlordId == landlordId && !b.IsSplitConfirmed)
            .OrderBy(b => b.DueDate)
            .ThenBy(b => b.Id)
            .Select(b => new { b.UtilityType, b.DueDate })
            .ToList();

        int pendingCount = pendingBills.Count;
        string pendingBillsText = $"{pendingCount} {(pendingCount == 1 ? "bill" : "bills")}";
        string pendingNote = pendingCount switch
        {
            0 => "All bills split",
            1 => $"{pendingBills[0].DueDate.ToString("MMMM", Invariant)} {pendingBills[0].UtilityType.ToLowerInvariant()}",
            _ => $"{pendingCount} utility bills awaiting split"
        };

        // 4. Recent payments (top 5)
        var recentPayments = _db.Payments
            .AsNoTracking()
            .Where(p => p.Room.Property.LandlordId == landlordId)
            .Include(p => p.Room)
            .Include(p => p.Tenant)
            .Include(p => p.RecordedByUser)
            .OrderByDescending(p => p.PaymentDate)
            .ThenByDescending(p => p.Id)
            .Take(5)
            .ToList()
            .Select(p => new PaymentRow
            {
                Id = p.Id,
                RoomId = p.RoomId,
                Room = p.Room.RoomNumber,
                Tenant = p.Tenant.FullName,
                Date = p.PaymentDate.ToString("MMM d, yyyy", Invariant),
                Amount = FormatPeso(p.AmountCentavos),
                Method = p.Method,
                Reference = string.IsNullOrWhiteSpace(p.ReferenceNumber) ? "—" : p.ReferenceNumber,
                RecordedBy = string.IsNullOrWhiteSpace(p.RecordedByUser?.FullName)
                    ? "—"
                    : p.RecordedByUser.FullName
            })
            .ToList();

        string unpaidNote = roomsWithBalanceCount switch
        {
            0 => "All accounts settled",
            1 => "1 room has a balance",
            _ => $"{roomsWithBalanceCount} rooms have a balance"
        };

        string occupancyNote = totalRooms == 0
            ? "No rooms added yet"
            : vacantRooms == 0
                ? "Full occupancy"
                : $"{vacantRooms} {(vacantRooms == 1 ? "vacant room" : "vacant rooms")}";

        return new DashboardViewModel
        {
            Greeting = BuildGreeting(now.Hour),
            MonthLabel = today.ToString("MMMM yyyy", Invariant),
            TotalUnpaid = FormatPeso(totalUnpaidCentavos),
            UnpaidNote = unpaidNote,
            Collected = FormatPeso(collectedThisMonthCentavos),
            CollectedPct = collectedPct,
            CollectedNote = collectedNote,
            Occupancy = $"{occupiedRooms} of {totalRooms} {(totalRooms == 1 ? "room" : "rooms")}",
            OccupancyNote = occupancyNote,
            PendingBills = pendingBillsText,
            PendingNote = pendingNote,
            Attention = attentionItems
                .OrderBy(x => x.Priority)
                .ThenBy(x => x.SortDueDate)
                .ThenByDescending(x => x.BalanceCentavos)
                .Take(8)
                .Select(x => x.Row)
                .ToList(),
            Trend = trendBars,
            RecentPayments = recentPayments
        };
    }

    private string GetCurrentLandlordId()
    {
        var landlordId = _httpContextAccessor.HttpContext?.User.FindFirstValue(AppClaimTypes.LandlordId);
        if (string.IsNullOrWhiteSpace(landlordId))
            throw new UnauthorizedAccessException("Authenticated user is missing the landlord_id claim.");

        return landlordId;
    }

    private string BuildGreeting(int hour)
    {
        string prefix = hour switch
        {
            < 12 => "Good morning",
            < 18 => "Good afternoon",
            _ => "Good evening"
        };

        var fullName = _httpContextAccessor.HttpContext?.User.FindFirstValue(AppClaimTypes.FullName);
        if (string.IsNullOrWhiteSpace(fullName))
            return prefix;

        var firstName = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        return string.IsNullOrWhiteSpace(firstName) ? prefix : $"{prefix}, {firstName}";
    }

    private static (long BalanceCentavos, string StatusClass, string StatusText, int Priority, DateOnly EarliestUnpaidDue)
        EvaluateAttentionStatus(IReadOnlyCollection<Charge> charges, DateOnly today)
    {
        var unpaid = charges
            .Select(c =>
            {
                long paid = c.PaymentAllocations.Sum(a => a.AmountCentavos);
                long remaining = Math.Max(0L, c.AmountCentavos - paid);
                return new { Charge = c, PaidCentavos = paid, RemainingCentavos = remaining };
            })
            .Where(x => x.RemainingCentavos > 0)
            .ToList();

        long totalBalance = unpaid.Sum(x => x.RemainingCentavos);
        if (totalBalance == 0)
            return (0L, "b-paid", "Paid", 99, DateOnly.MaxValue);

        var earliestDue = unpaid.Min(x => x.Charge.DueDate);

        var fullyUnpaidOverdue = unpaid
            .Where(x => x.Charge.DueDate < today && x.PaidCentavos == 0)
            .OrderBy(x => x.Charge.DueDate)
            .FirstOrDefault();

        if (fullyUnpaidOverdue is not null)
        {
            int daysOverdue = today.DayNumber - fullyUnpaidOverdue.Charge.DueDate.DayNumber;
            return (totalBalance, "b-late", $"Overdue · {daysOverdue} {(daysOverdue == 1 ? "day" : "days")}", 0, fullyUnpaidOverdue.Charge.DueDate);
        }

        if (unpaid.Any(x => x.PaidCentavos > 0))
            return (totalBalance, "b-part", "Partial", 2, earliestDue);

        int daysUntil = earliestDue.DayNumber - today.DayNumber;
        if (daysUntil < 0)
        {
            int daysOverdue = -daysUntil;
            return (totalBalance, "b-late", $"Overdue · {daysOverdue} {(daysOverdue == 1 ? "day" : "days")}", 0, earliestDue);
        }

        if (daysUntil == 0)
            return (totalBalance, "b-soon", "Due today", 1, earliestDue);

        if (daysUntil <= 7)
            return (totalBalance, "b-soon", $"Due in {daysUntil} {(daysUntil == 1 ? "day" : "days")}", 1, earliestDue);

        return (totalBalance, "b-soon", $"Due {earliestDue.ToString("MMM d", Invariant)}", 1, earliestDue);
    }

    private static string FormatPeso(long centavos)
    {
        decimal pesos = centavos / 100m;
        return $"₱{pesos.ToString("N2", Invariant)}";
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
