using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using UpaLog.Web.Models;
using UpaLog.Web.Services;

namespace UpaLog.Web.Controllers;

public class StatementsController : Controller
{
    private readonly IStatementService _statements;
    private readonly StatementCalculationService _calculator;
    private readonly StatementPdfService _pdfService;

    public StatementsController(
        IStatementService statements,
        StatementCalculationService calculator,
        StatementPdfService pdfService)
    {
        _statements = statements;
        _calculator = calculator;
        _pdfService = pdfService;
    }

    [HttpGet]
    public IActionResult Index(int? id) => View(_statements.Get(id));

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Generate(StatementRequest request)
    {
        if (!ModelState.IsValid)
        {
            return View("Index", BuildViewModelWithInput(request));
        }

        try
        {
            var id = _statements.Generate(request);
            TempData["Flash"] = "Statement generated.";
            return RedirectToAction(nameof(Index), new { id });
        }
        catch (InvalidOperationException ex)
        {
            ModelState.AddModelError("", ex.Message);
            return View("Index", BuildViewModelWithInput(request));
        }
    }

    [HttpGet]
    public IActionResult Download(int id)
    {
        if (id <= 0)
        {
            return NotFound();
        }

        try
        {
            var vm = _statements.Get(id);
            var historyRow = vm.History.FirstOrDefault(h => h.Id == id);
            var calculation = _statements.GetCalculationResult(id);

            if (calculation is null)
            {
                if (historyRow is null)
                {
                    return NotFound();
                }

                calculation = BuildFallbackCalculation(vm.Selected);
            }

            var pdfBytes = _pdfService.GeneratePdf(calculation);
            var rawNumber = !string.IsNullOrWhiteSpace(vm.Selected.Number) && vm.Selected.Number != "—"
                ? vm.Selected.Number
                : $"STMT-{id}";
            var safeNumber = new string(rawNumber
                .Select(c => char.IsLetterOrDigit(c) || c is '-' or '_' ? c : '-')
                .ToArray());

            return File(pdfBytes, "application/pdf", $"Statement-{safeNumber}.pdf");
        }
        catch (InvalidOperationException ex)
        {
            TempData["Flash"] = ex.Message;
            return RedirectToAction(nameof(Index), new { id });
        }
    }

    private StatementsViewModel BuildViewModelWithInput(StatementRequest request)
    {
        var vm = _statements.Get(null);
        if (!string.IsNullOrWhiteSpace(request.Period))
        {
            vm.DefaultPeriod = request.Period;
        }
        return vm;
    }

    private StatementCalculationResult BuildFallbackCalculation(StatementDetail detail)
    {
        var rentItem = detail.Items.FirstOrDefault(i =>
            i.Item.Contains("rent", StringComparison.OrdinalIgnoreCase));
        var rent = ParsePeso(rentItem?.Amount);
        var previousBalance = ParsePeso(detail.PreviousBalance);
        var paymentsReceived = ParsePeso(detail.PaymentsReceived);
        var dueDate = DateOnly.TryParse(
            detail.DueDate,
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out var parsedDue)
            ? parsedDue
            : DateOnly.FromDateTime(DateTime.Today);

        var utilities = new List<StatementUtilityInput>();
        foreach (var r in detail.Refs)
        {
            var matchingItem = detail.Items.FirstOrDefault(i =>
                string.Equals(i.Item, r.Utility, StringComparison.OrdinalIgnoreCase));
            var billTotal = Math.Max(0.01m, ParsePeso(r.BillTotal));
            var share = Math.Clamp(ParsePeso(matchingItem?.Amount), 0m, billTotal);

            utilities.Add(new StatementUtilityInput(
                UtilityName: string.IsNullOrWhiteSpace(r.Utility) ? "Utility" : r.Utility,
                ProviderName: string.IsNullOrWhiteSpace(r.Provider) ? "Provider" : r.Provider,
                AccountNumber: string.IsNullOrWhiteSpace(r.Account) ? "—" : r.Account,
                BillNumber: string.IsNullOrWhiteSpace(r.BillNo) ? "—" : r.BillNo,
                BillingPeriod: string.IsNullOrWhiteSpace(r.Period) ? detail.Period : r.Period,
                ProviderBillTotal: billTotal,
                PreviousReading: 0m,
                CurrentReading: 1m,
                TenantConsumption: 1m,
                TotalConsumption: 1m,
                AllocatedShare: share,
                HasAttachedProviderBill: true,
                AttachedFileName: "Attached provider bill"));
        }

        var payments = paymentsReceived > 0m
            ? new[] { new StatementPaymentInput(DateOnly.FromDateTime(DateTime.Today), paymentsReceived, "Recorded payment") }
            : Array.Empty<StatementPaymentInput>();

        return _calculator.Calculate(new StatementCalculationInput(
            PropertyName: string.IsNullOrWhiteSpace(detail.Property) ? "Upa Log" : detail.Property,
            RoomName: string.IsNullOrWhiteSpace(detail.Room) ? "Room" : detail.Room,
            TenantName: string.IsNullOrWhiteSpace(detail.Tenant) ? "Tenant" : detail.Tenant,
            BillingPeriod: string.IsNullOrWhiteSpace(detail.Period) ? "Current Period" : detail.Period,
            DueDate: dueDate,
            Rent: rent,
            PreviousBalance: previousBalance,
            Utilities: utilities,
            Payments: payments));
    }

    private static decimal ParsePeso(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return 0m;
        }

        var cleaned = text.Replace("₱", "").Replace(",", "").Replace("−", "-").Trim();
        return decimal.TryParse(cleaned, NumberStyles.Number, CultureInfo.InvariantCulture, out var value)
            ? Math.Max(0m, value)
            : 0m;
    }
}
