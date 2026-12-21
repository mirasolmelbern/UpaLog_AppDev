using System.Globalization;

namespace UpaLog.Web.Services;

/// <summary>
/// Business rules for rooms, payments and move-out (FR-04, FR-05, FR-11, FR-13).
/// Pure functions on whole centavos: no database and no HTTP, so the fake service and the
/// EF Core service call the same code. Views never call these; services do.
/// </summary>
public static class RoomRules
{
    public const int MinDueDay = 1;
    public const int MaxDueDay = 28;

    /// <summary>Payment methods (FR-04), in the order the form lists them.</summary>
    public static readonly string[] PaymentMethods = { "Cash", "GCash", "Bank transfer", "Other" };

    // ---------- money ----------

    /// <summary>Pesos typed in a form (5230.50) to whole centavos (523050).</summary>
    public static long ToCentavos(decimal pesos) =>
        (long)Math.Round(pesos * 100m, 0, MidpointRounding.AwayFromZero);

    public static decimal ToPesos(long centavos) => centavos / 100m;

    /// <summary>523050 → "₱5,230.50"; negative → "−₱5,230.50" (true minus sign, as in the UI).</summary>
    public static string Peso(long centavos)
    {
        var text = "₱" + (Math.Abs(centavos) / 100m).ToString("N2", CultureInfo.InvariantCulture);
        return centavos < 0 ? "\u2212\u2060" + text : text;   // minus + word joiner so it never wraps away from the number
    }

    // ---------- dates ----------

    /// <summary>5 → "5th", 1 → "1st", 22 → "22nd".</summary>
    public static string Ordinal(int n) =>
        n + (n % 100 is >= 11 and <= 13 ? "th" : (n % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" });

    private static readonly TimeZoneInfo Manila = FindManila();

    private static TimeZoneInfo FindManila()
    {
        foreach (var id in new[] { "Asia/Manila", "Singapore Standard Time" })
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
            catch (TimeZoneNotFoundException) { }
            catch (InvalidTimeZoneException) { }
        }
        return TimeZoneInfo.CreateCustomTimeZone("PHT", TimeSpan.FromHours(8), "PHT", "PHT");
    }

    /// <summary>Today's date in the Philippines, whatever time zone the server is in.</summary>
    public static DateOnly TodayInManila(TimeProvider clock) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), Manila).DateTime);

    /// <summary>The next date (today or later) that falls on the given due day.</summary>
    public static DateOnly NextDueDate(int dueDay, DateOnly today)
    {
        var thisMonth = new DateOnly(today.Year, today.Month, dueDay);
        return thisMonth >= today ? thisMonth : thisMonth.AddMonths(1);
    }

    // ---------- charge status (FR-05) ----------

    /// <summary>
    /// Paid when nothing is left. Overdue when something is left after the due date (no grace days).
    /// Otherwise Partial if something was paid, else Unpaid.
    /// </summary>
    public static ChargeState GetState(long amount, long paid, DateOnly dueDate, DateOnly today)
    {
        var left = amount - paid;
        if (left <= 0) return new ChargeState(ChargeStatus.Paid, 0, 0);
        if (today > dueDate) return new ChargeState(ChargeStatus.Overdue, today.DayNumber - dueDate.DayNumber, 0);
        return new ChargeState(paid > 0 ? ChargeStatus.Partial : ChargeStatus.Unpaid, 0, dueDate.DayNumber - today.DayNumber);
    }

    /// <summary>"Paid", "Partial", "Due today", "Due in 3 days", "Overdue · 5 days", "Overdue · 1 day".</summary>
    public static string Label(ChargeState s) => s.Status switch
    {
        ChargeStatus.Overdue => $"Overdue · {Days(s.DaysLate)}",
        ChargeStatus.Unpaid => DueIn(s.DaysLeft),
        _ => s.Status.ToString()
    };

    public static string DueIn(int daysLeft) => daysLeft == 0 ? "Due today" : $"Due in {Days(daysLeft)}";

    private static string Days(int n) => n == 1 ? "1 day" : $"{n} days";

    /// <summary>The site.css badge class for a status.</summary>
    public static string Badge(ChargeStatus s) => s switch
    {
        ChargeStatus.Overdue => "b-late",
        ChargeStatus.Partial => "b-part",
        ChargeStatus.Unpaid => "b-soon",
        _ => "b-paid"
    };

    // ---------- payment allocation (FR-04) ----------

    /// <summary>
    /// Applies an amount to the oldest unpaid charges first (by due date, then id).
    /// Returns what each charge receives and anything left over.
    /// </summary>
    public static AllocationResult Allocate(IEnumerable<OpenCharge> charges, long amount)
    {
        if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));

        var parts = new List<Allocation>();
        var left = amount;
        foreach (var c in charges.Where(c => c.Remaining > 0).OrderBy(c => c.DueDate).ThenBy(c => c.ChargeId))
        {
            if (left == 0) break;
            var take = Math.Min(left, c.Remaining);
            parts.Add(new Allocation(c.ChargeId, take));
            left -= take;
        }
        return new AllocationResult(parts, left);
    }

    // ---------- move-out settlement (FR-13) ----------

    /// <summary>
    /// The advance pays the oldest unpaid charges first, then the deposit covers what is left,
    /// then deductions are subtracted.
    /// Deposit to return = deposit − remaining balance − deductions (+ any advance left unused).
    /// A negative result is what the tenant still owes.
    /// </summary>
    public static Settlement Settle(IEnumerable<OpenCharge> charges, long advance, long deposit, long deductions)
    {
        if (advance < 0 || deposit < 0 || deductions < 0)
            throw new ArgumentOutOfRangeException(nameof(deductions), "Amounts cannot be negative.");

        var list = charges.Where(c => c.Remaining > 0).ToList();
        var unpaid = list.Sum(c => c.Remaining);

        var byAdvance = Allocate(list, advance);
        var advanceApplied = advance - byAdvance.Leftover;
        var afterAdvance = unpaid - advanceApplied;

        var paidByAdvance = byAdvance.Parts.ToDictionary(p => p.ChargeId, p => p.Amount);
        var stillOpen = list.Select(c => c with { Remaining = c.Remaining - paidByAdvance.GetValueOrDefault(c.ChargeId) });

        var byDeposit = Allocate(stillOpen, deposit);
        var depositApplied = deposit - byDeposit.Leftover;
        var depositLeft = deposit - depositApplied;
        var unpaidAfterDeposit = afterAdvance - depositApplied;   // > 0 only if the deposit ran out

        var toReturn = byAdvance.Leftover + depositLeft - deductions - unpaidAfterDeposit;

        return new Settlement(
            UnpaidBalance: unpaid,
            AdvanceApplied: advanceApplied,
            UnusedAdvance: byAdvance.Leftover,
            BalanceAfterAdvance: afterAdvance,
            DepositApplied: depositApplied,
            DepositLeftOver: byAdvance.Leftover + depositLeft,
            Deductions: deductions,
            AmountToReturn: Math.Max(0, toReturn),
            TenantOwes: Math.Max(0, -toReturn),
            AdvanceParts: byAdvance.Parts,
            DepositParts: byDeposit.Parts);
    }

    // ---------- reminder text (FR-11) ----------

    public static string ReminderText(string tenantName, string roomName, string propertyName,
                                      long amountOwed, DateOnly oldestDueDate)
    {
        var firstName = tenantName.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? tenantName;
        return $"Hi {firstName}, a friendly reminder that your balance for {roomName} is {Peso(amountOwed)}, " +
               $"which has been due since {oldestDueDate:MMM d}. Please settle it when you can. Thank you! - {propertyName}";
    }
}

public enum ChargeStatus { Unpaid, Partial, Paid, Overdue }

public readonly record struct ChargeState(ChargeStatus Status, int DaysLate, int DaysLeft);

/// <summary>A charge with what is still unpaid on it.</summary>
public record OpenCharge(int ChargeId, DateOnly DueDate, long Remaining);

public record Allocation(int ChargeId, long Amount);

public record AllocationResult(IReadOnlyList<Allocation> Parts, long Leftover);

public record Settlement(
    long UnpaidBalance,
    long AdvanceApplied,
    long UnusedAdvance,
    long BalanceAfterAdvance,
    long DepositApplied,
    long DepositLeftOver,
    long Deductions,
    long AmountToReturn,
    long TenantOwes,
    IReadOnlyList<Allocation> AdvanceParts,
    IReadOnlyList<Allocation> DepositParts);
