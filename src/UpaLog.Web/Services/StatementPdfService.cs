
using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace UpaLog.Web.Services;

public sealed class StatementPdfService
{
    static StatementPdfService()
    {
        // Use Community only if the project qualifies for its license.
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public byte[] GeneratePdf(StatementCalculationResult statement)
    {
        ArgumentNullException.ThrowIfNull(statement);

        if (string.IsNullOrWhiteSpace(statement.PropertyName) ||
            string.IsNullOrWhiteSpace(statement.TenantName) ||
            string.IsNullOrWhiteSpace(statement.BillingPeriod))
        {
            throw new InvalidOperationException(
                "Property, tenant, and billing period are required.");
        }

        return Document.Create(document =>
        {
            document.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(35);
                page.PageColor(Colors.White);

                page.DefaultTextStyle(style =>
                    style.FontFamily("Arial").FontSize(9));

                page.Header().Column(header =>
                {
                    header.Item()
                        .Text(statement.PropertyName)
                        .FontSize(18)
                        .Bold()
                        .FontColor(Colors.Blue.Darken2);

                    header.Item()
                        .Text("TENANT BILLING STATEMENT")
                        .FontSize(11)
                        .SemiBold();

                    header.Item()
                        .PaddingTop(5)
                        .LineHorizontal(1)
                        .LineColor(Colors.Grey.Lighten1);
                });

                page.Content().PaddingVertical(15).Column(content =>
                {
                    content.Spacing(12);

                    content.Item().Row(row =>
                    {
                        row.RelativeItem().Column(column =>
                        {
                            column.Item().Text("BILLED TO").Bold();
                            column.Item().Text(statement.TenantName);
                            column.Item().Text(statement.RoomName);
                        });

                        row.RelativeItem().AlignRight().Column(column =>
                        {
                            column.Item().Text("BILLING PERIOD").Bold();
                            column.Item().Text(statement.BillingPeriod);
                            column.Item().Text(
                                $"Issued: {statement.GeneratedAt.ToLocalTime():MMM dd, yyyy}");
                            column.Item().Text(
                                $"Due date: {statement.DueDate:MMM dd, yyyy}");
                        });
                    });

                    content.Item()
                        .Text("CHARGES")
                        .Bold()
                        .FontSize(11);

                    content.Item().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.RelativeColumn(3);
                            columns.RelativeColumn(4);
                            columns.RelativeColumn(2);
                        });

                        table.Header(header =>
                        {
                            header.Cell()
                                .Background(Colors.Grey.Lighten3)
                                .Padding(6)
                                .Text("Item").Bold();

                            header.Cell()
                                .Background(Colors.Grey.Lighten3)
                                .Padding(6)
                                .Text("Details").Bold();

                            header.Cell()
                                .Background(Colors.Grey.Lighten3)
                                .Padding(6)
                                .AlignRight()
                                .Text("Amount").Bold();
                        });

                        AddTableRow(
                            table,
                            "Monthly rent",
                            statement.BillingPeriod,
                            Money(statement.Rent));

                        foreach (var utility in statement.Utilities)
                        {
                            AddTableRow(
                                table,
                                utility.UtilityName,
                                $"{utility.Consumption:N2} units × " +
                                $"{Money(utility.RatePerUnit)} per unit",
                                Money(utility.AllocatedShare));
                        }

                        AddTableRow(
                            table,
                            "Previous balance",
                            "Unpaid from previous periods",
                            Money(statement.PreviousBalance));

                        AddTableRow(
                            table,
                            "Payments received",
                            "Payments recorded for this statement",
                            "−" + Money(statement.TotalPayments));
                    });

                    content.Item()
                        .BorderTop(1)
                        .BorderColor(Colors.Grey.Lighten1)
                        .PaddingTop(8)
                        .Column(totals =>
                        {
                            AddTotalRow(
                                totals,
                                "Rent",
                                Money(statement.Rent));

                            AddTotalRow(
                                totals,
                                "Utilities",
                                Money(statement.TotalUtilities));

                            AddTotalRow(
                                totals,
                                "Previous balance",
                                Money(statement.PreviousBalance));

                            AddTotalRow(
                                totals,
                                "Payments received",
                                "−" + Money(statement.TotalPayments));

                            totals.Item()
                                .PaddingTop(5)
                                .Background(Colors.Blue.Lighten5)
                                .Padding(10)
                                .Row(row =>
                                {
                                    row.RelativeItem()
                                        .Text("TOTAL AMOUNT DUE")
                                        .Bold()
                                        .FontSize(12);

                                    row.AutoItem()
                                        .Text(Money(statement.AmountDue))
                                        .Bold()
                                        .FontSize(14);
                                });

                            if (statement.CreditBalance > 0)
                            {
                                totals.Item()
                                    .AlignRight()
                                    .Text(
                                        $"Credit balance: {Money(statement.CreditBalance)}")
                                    .FontColor(Colors.Green.Darken2);
                            }
                        });

                    content.Item()
                        .PaddingTop(5)
                        .Text("PROVIDER BILL REFERENCES")
                        .Bold()
                        .FontSize(11);

                    foreach (var utility in statement.Utilities)
                    {
                        content.Item()
                            .Border(1)
                            .BorderColor(Colors.Grey.Lighten2)
                            .Padding(9)
                            .Column(reference =>
                            {
                                reference.Spacing(3);

                                reference.Item()
                                    .Text(utility.UtilityName)
                                    .Bold();

                                reference.Item()
                                    .Text($"Provider: {utility.ProviderName}");

                                reference.Item()
                                    .Text($"Account number: {utility.AccountNumber}");

                                reference.Item()
                                    .Text($"Bill number: {utility.BillNumber}");

                                reference.Item()
                                    .Text($"Provider billing period: {utility.BillingPeriod}");

                                reference.Item()
                                    .Text($"Provider bill total: {Money(utility.ProviderBillTotal)}");

                                reference.Item()
                                    .Text(
                                        $"Meter readings: {utility.PreviousReading:N2} to " +
                                        $"{utility.CurrentReading:N2}");

                                reference.Item()
                                    .Text($"Tenant consumption: {utility.Consumption:N2}");

                                reference.Item()
                                    .Text($"Rate per unit: {Money(utility.RatePerUnit)}");

                                reference.Item()
                                    .Text($"Tenant share: {Money(utility.AllocatedShare)}");

                                reference.Item()
                                    .Text($"Attached bill filename: {utility.AttachedFileName}");
                            });
                    }

                    content.Item()
                        .PaddingTop(8)
                        .Text(
                            "This document is a billing statement. " +
                            "Retain the provider bill reference for verification.")
                        .FontSize(8)
                        .FontColor(Colors.Grey.Darken1);
                });

                page.Footer()
                    .AlignCenter()
                    .DefaultTextStyle(style => style
                        .FontSize(8)
                        .FontColor(Colors.Grey.Darken1))
                    .Text(text =>
                    {
                        text.Span("Upa Log · Page ");
                        text.CurrentPageNumber();
                        text.Span(" of ");
                        text.TotalPages();
                    }); 
            });
        }).GeneratePdf();
    }

    private static void AddTableRow(
        TableDescriptor table,
        string item,
        string details,
        string amount)
    {
        table.Cell()
            .BorderBottom(0.5f)
            .BorderColor(Colors.Grey.Lighten2)
            .Padding(6)
            .Text(item);

        table.Cell()
            .BorderBottom(0.5f)
            .BorderColor(Colors.Grey.Lighten2)
            .Padding(6)
            .Text(details);

        table.Cell()
            .BorderBottom(0.5f)
            .BorderColor(Colors.Grey.Lighten2)
            .Padding(6)
            .AlignRight()
            .Text(amount);
    }

    private static void AddTotalRow(
        ColumnDescriptor column,
        string label,
        string amount)
    {
        column.Item().Row(row =>
        {
            row.RelativeItem().Text(label);
            row.AutoItem().Text(amount);
        });
    }

    private static string Money(decimal amount)
    {
        return "₱" + amount.ToString(
            "N2",
            CultureInfo.GetCultureInfo("en-PH"));
    }
}
