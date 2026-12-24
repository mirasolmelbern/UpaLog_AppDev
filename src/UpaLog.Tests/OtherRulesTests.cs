using System.ComponentModel.DataAnnotations;
using System.Globalization;
using UpaLog.Web.Data;
using UpaLog.Web.Models;
using UpaLog.Web.Models.Entities;
using UpaLog.Web.Services;
using Xunit;

namespace UpaLog.Tests;

// ---------- Gmail-only sign-in rule (FR-15) ----------
public class GmailUserValidatorTests
{
    private static async Task<bool> IsAccepted(string? userName, string? email)
    {
        var user = new ApplicationUser { UserName = userName, Email = email };
        var result = await new GmailUserValidator().ValidateAsync(null!, user);   // the manager is not used
        return result.Succeeded;
    }

    [Theory]
    [InlineData("rosario.aquino@gmail.com")]
    [InlineData("name+tag@gmail.com")]
    [InlineData("NAME@GMAIL.COM")]
    public async Task AcceptsGmailAddresses(string address)
    {
        Assert.True(await IsAccepted(address, address));
    }

    [Theory]
    [InlineData("name@yahoo.com")]
    [InlineData("name@gma")]
    [InlineData("name@gmail.com.ph")]
    [InlineData("name")]
    [InlineData("")]
    [InlineData(null)]
    public async Task RejectsEverythingElse(string? address)
    {
        Assert.False(await IsAccepted(address, address));
    }
}

// ---------- Form validation messages (spec section 8) ----------
public class InputValidationTests
{
    private static List<ValidationResult> Validate(object input)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(input, new ValidationContext(input), results, validateAllProperties: true);
        return results;
    }

    [Fact]
    public void NewRoom_WithValidValues_HasNoErrors()
    {
        var input = new NewRoomInput { RoomNumber = "Room 9", MonthlyRent = 4500m, DueDay = 5 };
        Assert.Empty(Validate(input));
    }

    [Fact]
    public void NewRoom_RequiresARoomNumber()
    {
        var input = new NewRoomInput { RoomNumber = "", MonthlyRent = 4500m, DueDay = 5 };
        Assert.Contains(Validate(input), r => r.ErrorMessage == "Please fill in room number.");
    }

    [Fact]
    public void NewRoom_RentMustBeGreaterThanZero()
    {
        var input = new NewRoomInput { RoomNumber = "Room 9", MonthlyRent = 0m, DueDay = 5 };
        Assert.Contains(Validate(input), r => r.ErrorMessage == "Enter an amount greater than 0.");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(29)]
    public void NewRoom_DueDayMustBeFrom1To28(int dueDay)
    {
        var input = new NewRoomInput { RoomNumber = "Room 9", MonthlyRent = 4500m, DueDay = dueDay };
        Assert.Contains(Validate(input), r => r.ErrorMessage == "Choose a day from 1 to 28.");
    }

    [Theory]
    [InlineData("0917 555 0101", true)]
    [InlineData("09175550101", true)]
    [InlineData("+639175550101", true)]
    [InlineData("12345", false)]
    [InlineData("hello", false)]
    public void NewTenant_ContactNumberFormat(string contact, bool valid)
    {
        var input = new NewTenantInput
        {
            RoomId = 1, Name = "Maria Santos", Contact = contact,
            MoveInDate = new DateOnly(2026, 12, 1), Advance = 4500m, Deposit = 4500m
        };
        Assert.Equal(valid, Validate(input).Count == 0);
    }

    [Fact]
    public void NewTenant_DepositCannotBeNegative()
    {
        var input = new NewTenantInput
        {
            RoomId = 1, Name = "Maria Santos", Contact = "0917 555 0101",
            MoveInDate = new DateOnly(2026, 12, 1), Advance = 4500m, Deposit = -1m
        };
        Assert.Contains(Validate(input), r => r.ErrorMessage == "The deposit can't be negative.");
    }

    [Fact]
    public void Payment_AmountMustBeGreaterThanZero()
    {
        var input = new PaymentInput { RoomId = 1, Amount = 0m, Date = new DateOnly(2026, 12, 24) };
        Assert.Contains(Validate(input), r => r.ErrorMessage == "Enter an amount greater than 0.");
    }

    [Fact]
    public void MoveOut_DeductionsCannotBeNegative()
    {
        var input = new MoveOutInput { RoomId = 1, MoveOutDate = new DateOnly(2026, 12, 24), Deductions = -5m };
        Assert.Contains(Validate(input), r => r.ErrorMessage == "Deductions can't be negative.");
    }
}

// ---------- Splitting a provider bill by usage (FR-09) ----------
public class UtilityCalculationServiceTests
{
    private static ReadingRow Row(int id, string room, string previous) =>
        new() { RoomId = id, Room = room, Tenant = "Tenant " + id, Previous = previous };

    private static decimal ShareOf(ReadingRow row) =>
        decimal.Parse(row.Share.Replace("₱", ""), CultureInfo.InvariantCulture);

    [Fact]
    public void SharesAddUpExactlyToTheBillTotal()
    {
        // Usage per room: 58, 71, 68, 69, 52, 51, 79 kWh. Bill: P3,862.40.
        var used = new decimal[] { 58, 71, 68, 69, 52, 51, 79 };
        var rows = used.Select((_, i) => Row(i + 1, $"Room {i + 1}", "0")).ToList();
        var current = used.Select((u, i) => (Key: i + 1, Value: u)).ToDictionary(x => x.Key, x => x.Value);

        var result = new UtilityCalculationService().CalculateShares(rows, current, 3862.40m);

        Assert.Equal(3862.40m, result.Sum(ShareOf));
        Assert.Equal(7, result.Count);
    }

    [Fact]
    public void RoundingLeftoverGoesToTheLargestShare_NothingIsLost()
    {
        // Three equal rooms and a P100 bill: 33 + 33 + 33 leaves P1, which is added to one share.
        var rows = new List<ReadingRow> { Row(1, "Room 1", "0"), Row(2, "Room 2", "0"), Row(3, "Room 3", "0") };
        var current = new Dictionary<int, decimal> { [1] = 10, [2] = 10, [3] = 10 };

        var result = new UtilityCalculationService().CalculateShares(rows, current, 100m);

        Assert.Equal(100m, result.Sum(ShareOf));
        Assert.All(result, r => Assert.InRange(ShareOf(r), 33m, 34m));
    }

    [Fact]
    public void ThousandsSeparatorInThePreviousReadingIsAccepted()
    {
        var rows = new List<ReadingRow> { Row(1, "Room 1", "1,204"), Row(2, "Room 2", "980") };
        var current = new Dictionary<int, decimal> { [1] = 1262, [2] = 1051 };

        var result = new UtilityCalculationService().CalculateShares(rows, current, 1000m);

        Assert.Equal("58", result[0].Used);
        Assert.Equal("71", result[1].Used);
    }

    [Fact]
    public void RejectsAReadingLowerThanThePreviousOne()
    {
        var rows = new List<ReadingRow> { Row(1, "Room 1", "500") };
        var current = new Dictionary<int, decimal> { [1] = 400 };

        Assert.Throws<InvalidOperationException>(
            () => new UtilityCalculationService().CalculateShares(rows, current, 1000m));
    }

    [Fact]
    public void RejectsABillTotalOfZero()
    {
        var rows = new List<ReadingRow> { Row(1, "Room 1", "0") };
        var current = new Dictionary<int, decimal> { [1] = 10 };

        Assert.Throws<InvalidOperationException>(
            () => new UtilityCalculationService().CalculateShares(rows, current, 0m));
    }

    [Fact]
    public void RejectsMissingReadings()
    {
        var rows = new List<ReadingRow> { Row(1, "Room 1", "0"), Row(2, "Room 2", "0") };
        var current = new Dictionary<int, decimal> { [1] = 10 };   // Room 2 has no reading

        Assert.Throws<InvalidOperationException>(
            () => new UtilityCalculationService().CalculateShares(rows, current, 1000m));
    }

    [Fact]
    public void RejectsZeroTotalConsumption()
    {
        var rows = new List<ReadingRow> { Row(1, "Room 1", "100"), Row(2, "Room 2", "100") };
        var current = new Dictionary<int, decimal> { [1] = 100, [2] = 100 };

        Assert.Throws<InvalidOperationException>(
            () => new UtilityCalculationService().CalculateShares(rows, current, 1000m));
    }
}
