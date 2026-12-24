using UpaLog.Web.Services;
using Xunit;

namespace UpaLog.Tests;

// Tests for RoomRules: the money, status, payment and move-out rules from the spec.
// All amounts are whole centavos (450000 = P4,500.00).
public class RoomRulesTests
{
    private static readonly DateOnly Today = new(2026, 12, 24);

    // ---------- money ----------

    [Fact]
    public void ToCentavos_ConvertsPesosTypedInAForm()
    {
        Assert.Equal(523_050L, RoomRules.ToCentavos(5230.50m));
        Assert.Equal(1L, RoomRules.ToCentavos(0.005m));   // rounds half away from zero
    }

    [Fact]
    public void Peso_FormatsWithSignAndTwoDecimals()
    {
        Assert.Equal("₱5,230.50", RoomRules.Peso(523_050));
        Assert.Equal("₱0.00", RoomRules.Peso(0));
        Assert.StartsWith("\u2212", RoomRules.Peso(-100));   // negative uses a true minus sign
    }

    // ---------- dates ----------

    [Theory]
    [InlineData(1, "1st")]
    [InlineData(2, "2nd")]
    [InlineData(3, "3rd")]
    [InlineData(5, "5th")]
    [InlineData(11, "11th")]
    [InlineData(12, "12th")]
    [InlineData(13, "13th")]
    [InlineData(22, "22nd")]
    public void Ordinal_AddsTheRightSuffix(int day, string expected)
    {
        Assert.Equal(expected, RoomRules.Ordinal(day));
    }

    [Fact]
    public void NextDueDate_UsesThisMonthWhenTheDayHasNotPassed()
    {
        Assert.Equal(new DateOnly(2026, 12, 28), RoomRules.NextDueDate(28, Today));
        Assert.Equal(Today, RoomRules.NextDueDate(24, Today));   // due today counts as upcoming
    }

    [Fact]
    public void NextDueDate_RollsToNextMonthWhenTheDayHasPassed()
    {
        Assert.Equal(new DateOnly(2027, 1, 5), RoomRules.NextDueDate(5, Today));
    }

    [Fact]
    public void NextDueDate_Day28ExistsInFebruary()
    {
        Assert.Equal(new DateOnly(2027, 2, 28), RoomRules.NextDueDate(28, new DateOnly(2027, 2, 10)));
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    [Fact]
    public void TodayInManila_IsEightHoursAheadOfUtc()
    {
        // 8:00 pm UTC on Dec 24 is already 4:00 am on Dec 25 in Manila.
        var clock = new FixedClock(new DateTimeOffset(2026, 12, 24, 20, 0, 0, TimeSpan.Zero));
        Assert.Equal(new DateOnly(2026, 12, 25), RoomRules.TodayInManila(clock));
    }

    // ---------- charge status (FR-05) ----------

    [Fact]
    public void GetState_PaidWhenNothingIsLeft()
    {
        var state = RoomRules.GetState(450_000, 450_000, new DateOnly(2026, 12, 5), Today);
        Assert.Equal(ChargeStatus.Paid, state.Status);
        Assert.Equal("Paid", RoomRules.Label(state));
    }

    [Fact]
    public void GetState_OverdueCountsDaysAfterTheDueDate()
    {
        var state = RoomRules.GetState(450_000, 0, new DateOnly(2026, 12, 19), Today);
        Assert.Equal(ChargeStatus.Overdue, state.Status);
        Assert.Equal(5, state.DaysLate);
        Assert.Equal("Overdue · 5 days", RoomRules.Label(state));
    }

    [Fact]
    public void Label_UsesSingularForOneDayLate()
    {
        var state = RoomRules.GetState(450_000, 0, new DateOnly(2026, 12, 23), Today);
        Assert.Equal("Overdue · 1 day", RoomRules.Label(state));
    }

    [Fact]
    public void GetState_PartialPaymentAfterTheDueDateIsStillOverdue()
    {
        var state = RoomRules.GetState(500_000, 380_000, new DateOnly(2026, 12, 10), Today);
        Assert.Equal(ChargeStatus.Overdue, state.Status);
    }

    [Fact]
    public void GetState_PartialBeforeTheDueDate()
    {
        var state = RoomRules.GetState(500_000, 200_000, new DateOnly(2026, 12, 30), Today);
        Assert.Equal(ChargeStatus.Partial, state.Status);
        Assert.Equal("Partial", RoomRules.Label(state));
    }

    [Theory]
    [InlineData(27, "Due in 3 days")]
    [InlineData(25, "Due in 1 day")]
    [InlineData(24, "Due today")]
    public void GetState_UnpaidShowsHowManyDaysAreLeft(int dueDay, string expectedLabel)
    {
        var state = RoomRules.GetState(450_000, 0, new DateOnly(2026, 12, dueDay), Today);
        Assert.Equal(ChargeStatus.Unpaid, state.Status);
        Assert.Equal(expectedLabel, RoomRules.Label(state));
    }

    // ---------- payment allocation (FR-04) ----------

    [Fact]
    public void Allocate_PaysTheOldestChargeFirst()
    {
        var charges = new[]
        {
            new OpenCharge(1, new DateOnly(2026, 12, 5), 450_000),   // newer
            new OpenCharge(2, new DateOnly(2026, 11, 5), 450_000),   // older
        };

        var result = RoomRules.Allocate(charges, 600_000);

        Assert.Equal(0L, result.Leftover);
        Assert.Equal(2, result.Parts.Count);
        Assert.Equal(new Allocation(2, 450_000), result.Parts[0]);
        Assert.Equal(new Allocation(1, 150_000), result.Parts[1]);
    }

    [Fact]
    public void Allocate_ReturnsTheExtraWhenPaymentIsMoreThanTheBalance()
    {
        var charges = new[] { new OpenCharge(1, new DateOnly(2026, 12, 5), 450_000) };

        var result = RoomRules.Allocate(charges, 500_000);

        Assert.Equal(50_000L, result.Leftover);   // asks "record the extra as advance?"
        Assert.Equal(450_000L, result.Parts.Sum(p => p.Amount));
    }

    [Fact]
    public void Allocate_SkipsChargesThatAreAlreadyPaid()
    {
        var charges = new[]
        {
            new OpenCharge(1, new DateOnly(2026, 11, 5), 0),
            new OpenCharge(2, new DateOnly(2026, 12, 5), 100_000),
        };

        var result = RoomRules.Allocate(charges, 100_000);

        Assert.Single(result.Parts);
        Assert.Equal(2, result.Parts[0].ChargeId);
    }

    [Fact]
    public void Allocate_RejectsANegativeAmount()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => RoomRules.Allocate(Array.Empty<OpenCharge>(), -1));
    }

    // ---------- move-out settlement (FR-13) ----------

    // The spec's example: balance P5,230.50, advance P4,500, deposit P4,500 -> return P3,769.50.
    [Fact]
    public void Settle_SpecExample_ReturnsP3769_50()
    {
        var charges = new[]
        {
            new OpenCharge(1, new DateOnly(2026, 12, 10), 48_050),    // Nov electricity
            new OpenCharge(2, new DateOnly(2026, 12, 10), 25_000),    // Nov water
            new OpenCharge(3, new DateOnly(2026, 12, 5), 450_000),    // Dec rent
        };

        var s = RoomRules.Settle(charges, advance: 450_000, deposit: 450_000, deductions: 0);

        Assert.Equal(523_050L, s.UnpaidBalance);
        Assert.Equal(450_000L, s.AdvanceApplied);
        Assert.Equal(73_050L, s.DepositApplied);
        Assert.Equal(376_950L, s.AmountToReturn);
        Assert.Equal(0L, s.TenantOwes);
        Assert.Equal("₱3,769.50", RoomRules.Peso(s.AmountToReturn));
    }

    [Fact]
    public void Settle_DeductionsComeOffTheDeposit()
    {
        var charges = new[] { new OpenCharge(1, new DateOnly(2026, 12, 5), 450_000) };

        var s = RoomRules.Settle(charges, advance: 450_000, deposit: 450_000, deductions: 50_000);

        Assert.Equal(400_000L, s.AmountToReturn);
        Assert.Equal(0L, s.TenantOwes);
    }

    [Fact]
    public void Settle_DeductionsLargerThanTheDeposit_TenantOwesTheDifference()
    {
        var charges = new[] { new OpenCharge(1, new DateOnly(2026, 12, 18), 500_000) };

        var s = RoomRules.Settle(charges, advance: 500_000, deposit: 500_000, deductions: 600_000);

        Assert.Equal(0L, s.AmountToReturn);
        Assert.Equal(100_000L, s.TenantOwes);
    }

    [Fact]
    public void Settle_BalanceLargerThanAdvanceAndDeposit_TenantOwesTheRest()
    {
        var charges = new[] { new OpenCharge(1, new DateOnly(2026, 12, 5), 1_000_000) };

        var s = RoomRules.Settle(charges, advance: 100_000, deposit: 200_000, deductions: 0);

        Assert.Equal(0L, s.AmountToReturn);
        Assert.Equal(700_000L, s.TenantOwes);
    }

    [Fact]
    public void Settle_UnusedAdvanceIsReturnedWithTheDeposit()
    {
        var charges = new[] { new OpenCharge(1, new DateOnly(2026, 12, 5), 100_000) };

        var s = RoomRules.Settle(charges, advance: 300_000, deposit: 200_000, deductions: 0);

        Assert.Equal(200_000L, s.UnusedAdvance);
        Assert.Equal(400_000L, s.AmountToReturn);
    }

    [Fact]
    public void Settle_NoBalance_ReturnsTheWholeDeposit()
    {
        var s = RoomRules.Settle(Array.Empty<OpenCharge>(), advance: 0, deposit: 450_000, deductions: 0);

        Assert.Equal(450_000L, s.AmountToReturn);
        Assert.Equal(0L, s.UnpaidBalance);
    }

    [Fact]
    public void Settle_RejectsNegativeAmounts()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => RoomRules.Settle(Array.Empty<OpenCharge>(), advance: 0, deposit: 0, deductions: -1));
    }

    // ---------- reminder text (FR-11) ----------

    [Fact]
    public void ReminderText_UsesTheFirstNameAndTheAmount()
    {
        var text = RoomRules.ReminderText(
            "Maria Santos", "Room 1", "Sampaguita Boarding House", 523_050, new DateOnly(2026, 12, 5));

        Assert.Contains("Hi Maria", text);
        Assert.Contains("Room 1", text);
        Assert.Contains("₱5,230.50", text);
        Assert.Contains("Sampaguita Boarding House", text);
    }
}
