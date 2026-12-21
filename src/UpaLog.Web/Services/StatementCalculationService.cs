
namespace UpaLog.Web.Services;

public sealed class StatementCalculationService
{
    public StatementCalculationResult Calculate(
        StatementCalculationInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        ValidateRequiredText(input.PropertyName, "Property name");
        ValidateRequiredText(input.RoomName, "Room name");
        ValidateRequiredText(input.TenantName, "Tenant name");
        ValidateRequiredText(input.BillingPeriod, "Billing period");

        if (input.Rent < 0)
            throw new InvalidOperationException("Rent cannot be negative.");

        if (input.PreviousBalance < 0)
            throw new InvalidOperationException(
                "Previous balance cannot be negative.");

        if (input.Utilities is null)
            throw new InvalidOperationException(
                "Utility information is required.");

        if (input.Payments is null)
            throw new InvalidOperationException(
                "Payment information is required.");

        var utilityResults = new List<StatementUtilityResult>();

        foreach (var utility in input.Utilities)
        {
            ValidateRequiredText(utility.UtilityName, "Utility name");
            ValidateRequiredText(utility.ProviderName, "Provider name");
            ValidateRequiredText(utility.AccountNumber, "Provider account number");
            ValidateRequiredText(utility.BillNumber, "Provider bill number");
            ValidateRequiredText(utility.BillingPeriod, "Provider bill period");

            if (!utility.HasAttachedProviderBill)
            {
                throw new InvalidOperationException(
                    $"The provider bill for {utility.UtilityName} must be attached before generating the statement.");
            }

            if (utility.ProviderBillTotal <= 0)
                throw new InvalidOperationException(
                    $"The provider bill total for {utility.UtilityName} must be greater than zero.");

            if (utility.TotalConsumption <= 0)
                throw new InvalidOperationException(
                    $"Total {utility.UtilityName} consumption must be greater than zero.");

            if (utility.PreviousReading < 0 ||
                utility.CurrentReading < 0)
            {
                throw new InvalidOperationException(
                    $"Meter readings for {utility.UtilityName} cannot be negative.");
            }

            if (utility.CurrentReading < utility.PreviousReading)
            {
                throw new InvalidOperationException(
                    $"The current {utility.UtilityName} reading cannot be lower than the previous reading.");
            }

            var calculatedConsumption =
                utility.CurrentReading - utility.PreviousReading;

            if (calculatedConsumption != utility.TenantConsumption)
            {
                throw new InvalidOperationException(
                    $"The recorded {utility.UtilityName} consumption does not match the meter readings.");
            }

            if (utility.TenantConsumption < 0 ||
                utility.TenantConsumption > utility.TotalConsumption)
            {
                throw new InvalidOperationException(
                    $"Invalid {utility.UtilityName} consumption for this tenant.");
            }

            if (utility.AllocatedShare < 0 ||
                utility.AllocatedShare > utility.ProviderBillTotal)
            {
                throw new InvalidOperationException(
                    $"Invalid allocated share for {utility.UtilityName}.");
            }

            // The rate is informational. The allocated share is taken
            // from the actual split result so rounding adjustments made
            // during the utility split are preserved.
            var ratePerUnit = Math.Round(
                utility.ProviderBillTotal / utility.TotalConsumption,
                4,
                MidpointRounding.AwayFromZero);

            utilityResults.Add(new StatementUtilityResult(
                utility.UtilityName,
                utility.ProviderName,
                utility.AccountNumber,
                utility.BillNumber,
                utility.BillingPeriod,
                utility.ProviderBillTotal,
                utility.PreviousReading,
                utility.CurrentReading,
                utility.TenantConsumption,
                ratePerUnit,
                utility.AllocatedShare,
                utility.AttachedFileName));
        }

        if (input.Payments.Any(payment => payment.Amount <= 0))
        {
            throw new InvalidOperationException(
                "Payment amounts must be greater than zero.");
        }

        var totalRent = RoundMoney(input.Rent);

        var totalUtilities = RoundMoney(
            utilityResults.Sum(item => item.AllocatedShare));

        var previousBalance = RoundMoney(input.PreviousBalance);

        var totalPayments = RoundMoney(
            input.Payments.Sum(payment => payment.Amount));

        var totalBeforePayments = RoundMoney(
            totalRent + totalUtilities + previousBalance);

        var amountDue = RoundMoney(
            Math.Max(0, totalBeforePayments - totalPayments));

        var creditBalance = RoundMoney(
            Math.Max(0, totalPayments - totalBeforePayments));

        return new StatementCalculationResult(
            input.PropertyName,
            input.RoomName,
            input.TenantName,
            input.BillingPeriod,
            input.DueDate,
            totalRent,
            utilityResults,
            totalUtilities,
            previousBalance,
            input.Payments.ToList(),
            totalPayments,
            totalBeforePayments,
            amountDue,
            creditBalance,
            DateTimeOffset.UtcNow);
    }

    private static decimal RoundMoney(decimal amount)
    {
        return Math.Round(
            amount,
            2,
            MidpointRounding.AwayFromZero);
    }

    private static void ValidateRequiredText(
        string? value,
        string fieldName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException(
                $"{fieldName} is required.");
        }
    }
}

public sealed record StatementCalculationInput(
    string PropertyName,
    string RoomName,
    string TenantName,
    string BillingPeriod,
    DateOnly DueDate,
    decimal Rent,
    decimal PreviousBalance,
    IReadOnlyCollection<StatementUtilityInput> Utilities,
    IReadOnlyCollection<StatementPaymentInput> Payments);

public sealed record StatementUtilityInput(
    string UtilityName,
    string ProviderName,
    string AccountNumber,
    string BillNumber,
    string BillingPeriod,
    decimal ProviderBillTotal,
    decimal PreviousReading,
    decimal CurrentReading,
    decimal TenantConsumption,
    decimal TotalConsumption,
    decimal AllocatedShare,
    bool HasAttachedProviderBill,
    string AttachedFileName);

public sealed record StatementPaymentInput(
    DateOnly PaymentDate,
    decimal Amount,
    string ReferenceNumber);

public sealed record StatementUtilityResult(
    string UtilityName,
    string ProviderName,
    string AccountNumber,
    string BillNumber,
    string BillingPeriod,
    decimal ProviderBillTotal,
    decimal PreviousReading,
    decimal CurrentReading,
    decimal Consumption,
    decimal RatePerUnit,
    decimal AllocatedShare,
    string AttachedFileName);

public sealed record StatementCalculationResult(
    string PropertyName,
    string RoomName,
    string TenantName,
    string BillingPeriod,
    DateOnly DueDate,
    decimal Rent,
    IReadOnlyList<StatementUtilityResult> Utilities,
    decimal TotalUtilities,
    decimal PreviousBalance,
    IReadOnlyList<StatementPaymentInput> Payments,
    decimal TotalPayments,
    decimal TotalBeforePayments,
    decimal AmountDue,
    decimal CreditBalance,
    DateTimeOffset GeneratedAt);
