using UpaLog.Web.Models;

namespace UpaLog.Web.Services;

// UI-phase implementations. Replace each with an EF Core class and change the matching line in Program.cs.
public class FakeDashboardService : IDashboardService { public DashboardViewModel Get() => FakeData.Dashboard; }

public class FakeRoomService : IRoomService
{
    public RoomsViewModel List(string? query, string? filter) => FakeData.Rooms;
    public RoomDetailViewModel? Get(int id) => FakeData.RoomDetail;
    public void Create(NewRoomInput input) { }
    public void RecordPayment(PaymentInput input) { }
    public MoveOutViewModel? GetMoveOut(int id) => FakeData.MoveOut;
    public void MoveOut(MoveOutInput input) { }
}


public class FakeUtilityService : IUtilityService
{
    private readonly object _lock = new();

    private readonly UtilityCalculationService _calculator;
    private readonly IUtilityFileStorageService _fileStorage;

    private UtilitiesViewModel _data = Copy(FakeData.Utilities);

    public FakeUtilityService(
        UtilityCalculationService calculator,
        IUtilityFileStorageService fileStorage)
    {
        _calculator = calculator;
        _fileStorage = fileStorage;
    }

    public UtilitiesViewModel Get()
    {
        lock (_lock)
        {
            return Copy(_data);
        }
    }

    public void ConfirmSplit(
        BillInput bill,
        IDictionary<int, decimal> readings)
    {
        lock (_lock)
        {
            if (bill.DueDate == default)
            {
                throw new InvalidOperationException(
                    "Please provide a valid bill due date.");
            }

            if (string.IsNullOrWhiteSpace(bill.AccountNumber) ||
                string.IsNullOrWhiteSpace(bill.BillNumber) ||
                string.IsNullOrWhiteSpace(bill.BillPeriod) ||
                string.IsNullOrWhiteSpace(bill.Provider))
            {
                throw new InvalidOperationException(
                    "Complete all provider bill details before confirming.");
            }

            if (bill.BillTotal <= 0)
            {
                throw new InvalidOperationException(
                    "Enter an amount greater than zero.");
            }

            string? fileError = _calculator.ValidateBillFile(
                bill.BillFile);

            if (fileError != null)
            {
                throw new InvalidOperationException(fileError);
            }

            if (bill.Utility != "Electricity" &&
                bill.Utility != "Water")
            {
                throw new InvalidOperationException(
                    "Select a valid utility.");
            }

            // Calculate shares without changing the original data
            // unless all validations have passed.
            var calculatedReadings = _calculator.CalculateShares(
                _data.Readings,
                readings,
                bill.BillTotal);

            var storedFile = _fileStorage
                .SaveAsync(bill.BillFile!)
                .GetAwaiter()
                .GetResult();

            // Update the in-memory fake data.
            _data.BillUtility = bill.Utility;
            _data.Provider = bill.Provider;
            _data.AccountNumber = bill.AccountNumber;
            _data.BillNumber = bill.BillNumber;
            _data.BillPeriod = bill.BillPeriod;
            _data.BillTotal = bill.BillTotal.ToString(
                "N2",
                System.Globalization.CultureInfo.InvariantCulture);
            _data.DueDate = bill.DueDate.ToString("yyyy-MM-dd");

            _data.AttachedFile = storedFile.OriginalFileName;
            _data.AttachedSize =
                Math.Max(1, storedFile.SizeBytes / 1024.0).ToString("N0") + " KB";
            _data.AttachedStorageKey = storedFile.StorageKey;

            _data.Readings = calculatedReadings;

            _data.UsedUnit = bill.Utility == "Electricity"
                ? "kWh"
                : "m³";

            _data.TotalUsed = calculatedReadings.Sum(r =>
                decimal.Parse(
                    r.Used,
                    System.Globalization.CultureInfo.InvariantCulture))
                .ToString(
                    "N2",
                    System.Globalization.CultureInfo.InvariantCulture);

            _data.TotalShare = "₱" + bill.BillTotal.ToString(
                "N2",
                System.Globalization.CultureInfo.InvariantCulture);

            _data.Recent.Insert(0, new BillRow
            {
                Utility = bill.Utility + " · " + bill.BillPeriod,
                Provider = bill.Provider,
                Period = bill.BillPeriod,
                Total = "₱" + bill.BillTotal.ToString(
                    "N2",
                    System.Globalization.CultureInfo.InvariantCulture),
                Status = "b-paid",
                StatusText = "Split confirmed",
                FileName = _data.AttachedFile,
                StorageKey = storedFile.StorageKey
            });
        }
    }

    private static UtilitiesViewModel Copy(UtilitiesViewModel source)
    {
        return new UtilitiesViewModel
        {
            BillUtility = source.BillUtility,
            Provider = source.Provider,
            AccountNumber = source.AccountNumber,
            BillNumber = source.BillNumber,
            BillPeriod = source.BillPeriod,
            BillTotal = source.BillTotal,
            DueDate = source.DueDate,
            AttachedFile = source.AttachedFile,
            AttachedSize = source.AttachedSize,
            AttachedStorageKey = source.AttachedStorageKey,
            UsedUnit = source.UsedUnit,
            TotalUsed = source.TotalUsed,
            TotalShare = source.TotalShare,

            Readings = source.Readings.Select(r => new ReadingRow
            {
                RoomId = r.RoomId,
                Room = r.Room,
                Tenant = r.Tenant,
                Previous = r.Previous,
                Current = r.Current,
                Used = r.Used,
                Share = r.Share
            }).ToList(),

            Recent = source.Recent.Select(b => new BillRow
            {
                Utility = b.Utility,
                Provider = b.Provider,
                Period = b.Period,
                Total = b.Total,
                Status = b.Status,
                StatusText = b.StatusText,
                FileName = b.FileName,
                StorageKey = b.StorageKey
            }).ToList()
        };
    }
}


public class FakeStatementService : IStatementService
{
    private const string PropertyName = "Sampaguita Boarding House";
    private const string PropertyAddress = "123 Mabini Street, Barangay San Roque, Quezon City";

    private static readonly System.Globalization.CultureInfo Invariant =
        System.Globalization.CultureInfo.InvariantCulture;

    private static readonly Dictionary<int, FakeTenantProfile> TenantProfiles = new()
    {
        [1] = new(1, "Room 1", "Maria Santos", 4500m, 730.50m, 5),
        [2] = new(2, "Room 2", "Jose Reyes", 4500m, 0m, 5),
        [3] = new(3, "Room 3", "Ana Dela Cruz", 5000m, 1200m, 10),
        [4] = new(4, "Room 4", "Carlo Mendoza", 5000m, 0m, 18),
        [6] = new(6, "Room 6", "Liza Ramos", 4000m, 0m, 15),
        [7] = new(7, "Room 7", "Paolo Garcia", 4000m, 615.25m, 13),
        [8] = new(8, "Room 8", "Grace Villanueva", 5500m, 0m, 10)
    };

    private readonly object _lock = new();
    private readonly StatementCalculationService _calculator;
    private readonly IUtilityService _utilities;
    private readonly List<StoredStatement> _records;
    private int _nextId;

    public FakeStatementService(
        StatementCalculationService calculator,
        IUtilityService utilities)
    {
        _calculator = calculator;
        _utilities = utilities;
        _records = SeedInitialStatements();
        _nextId = _records.Count == 0 ? 1 : _records.Max(r => r.Id) + 1;
    }

    public StatementsViewModel Get(int? id)
    {
        lock (_lock)
        {
            var selected = id.HasValue
                ? _records.FirstOrDefault(r => r.Id == id.Value) ?? _records.FirstOrDefault()
                : _records.FirstOrDefault();

            return new StatementsViewModel
            {
                Tenants = FakeData.Statements.Tenants
                    .Select(t => new TenantOption { Value = t.Value, Text = t.Text })
                    .ToList(),
                DefaultPeriod = FakeData.Statements.DefaultPeriod,
                History = _records.Select(r => new StatementRow
                {
                    Id = r.Row.Id,
                    Room = r.Row.Room,
                    Tenant = r.Row.Tenant,
                    Period = r.Row.Period,
                    Total = r.Row.Total,
                    Generated = r.Row.Generated
                }).ToList(),
                Selected = selected is null
                    ? BuildEmptyDetail()
                    : CopyDetail(selected.Detail)
            };
        }
    }

    public int Generate(StatementRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var period = (request.Period ?? "").Trim();
        if (string.IsNullOrWhiteSpace(period))
        {
            throw new InvalidOperationException("Billing period is required.");
        }

        if (!TenantProfiles.TryGetValue(request.TenantId, out var profile))
        {
            throw new InvalidOperationException("Select a valid active tenant.");
        }

        var utilitySnapshot = _utilities.Get();
        var utilityInputs = BuildUtilityInputs(utilitySnapshot, profile.TenantId);

        var dueDate = DateOnly.TryParse(
            utilitySnapshot.DueDate,
            Invariant,
            System.Globalization.DateTimeStyles.None,
            out var parsedDue)
            ? parsedDue
            : DateOnly.FromDateTime(DateTime.Today).AddDays(7);

        var calcInput = new StatementCalculationInput(
            PropertyName: PropertyName,
            RoomName: profile.Room,
            TenantName: profile.Tenant,
            BillingPeriod: period,
            DueDate: dueDate,
            Rent: profile.MonthlyRent,
            PreviousBalance: profile.PreviousBalance,
            Utilities: utilityInputs,
            Payments: Array.Empty<StatementPaymentInput>());

        var result = _calculator.Calculate(calcInput);

        lock (_lock)
        {
            var id = _nextId++;
            var number = GenerateUniqueNumber(period, profile.Room, profile.TenantId);
            var stored = BuildStoredStatement(id, number, result, utilitySnapshot.UsedUnit);
            _records.Insert(0, stored);
            return id;
        }
    }

    public StatementCalculationResult? GetCalculationResult(int id)
    {
        lock (_lock)
        {
            return _records.FirstOrDefault(r => r.Id == id)?.Calculation;
        }
    }

    private List<StoredStatement> SeedInitialStatements()
    {
        var list = new List<StoredStatement>();

        var dec1 = _calculator.Calculate(new StatementCalculationInput(
            PropertyName, "Room 1", "Maria Santos", "December 2026",
            new DateOnly(2026, 12, 22), 4500m, 730.50m,
            new[]
            {
                new StatementUtilityInput(
                    "Electricity", "Meralco", "3001 2345 67", "MR-2612-884421",
                    "Nov 12 – Dec 11, 2026", 3862.40m, 1204m, 1262m, 58m, 448m, 500.04m,
                    true, "Meralco-Dec-2026.pdf")
            },
            Array.Empty<StatementPaymentInput>()));
        list.Add(BuildStoredStatement(1, "UL-2612-R01", dec1, "kWh", "Dec 15, 2026"));

        var nov1 = _calculator.Calculate(new StatementCalculationInput(
            PropertyName, "Room 1", "Maria Santos", "November 2026",
            new DateOnly(2026, 11, 22), 4500m, 260.10m,
            new[]
            {
                new StatementUtilityInput(
                    "Electricity", "Meralco", "3001 2345 67", "MR-2611-841022",
                    "Oct 12 – Nov 11, 2026", 3540.10m, 1152m, 1204m, 52m, 383m, 480.50m,
                    true, "Meralco-Nov-2026.pdf")
            },
            Array.Empty<StatementPaymentInput>()));
        list.Add(BuildStoredStatement(2, "UL-2611-R01", nov1, "kWh", "Nov 14, 2026"));

        var oct1 = _calculator.Calculate(new StatementCalculationInput(
            PropertyName, "Room 1", "Maria Santos", "October 2026",
            new DateOnly(2026, 10, 22), 4500m, 210.30m,
            new[]
            {
                new StatementUtilityInput(
                    "Electricity", "Meralco", "3001 2345 67", "MR-2610-799114",
                    "Sep 12 – Oct 11, 2026", 3712.55m, 1100m, 1152m, 52m, 402m, 480.00m,
                    true, "Meralco-Oct-2026.pdf")
            },
            Array.Empty<StatementPaymentInput>()));
        list.Add(BuildStoredStatement(3, "UL-2610-R01", oct1, "kWh", "Oct 14, 2026"));

        var dec2 = _calculator.Calculate(new StatementCalculationInput(
            PropertyName, "Room 2", "Jose Reyes", "December 2026",
            new DateOnly(2026, 12, 22), 4500m, 0m,
            new[]
            {
                new StatementUtilityInput(
                    "Electricity", "Meralco", "3001 2345 67", "MR-2612-884421",
                    "Nov 12 – Dec 11, 2026", 3862.40m, 980m, 1051m, 71m, 448m, 612.12m,
                    true, "Meralco-Dec-2026.pdf")
            },
            Array.Empty<StatementPaymentInput>()));
        list.Add(BuildStoredStatement(4, "UL-2612-R02", dec2, "kWh", "Dec 15, 2026"));

        return list;
    }

    private static List<StatementUtilityInput> BuildUtilityInputs(
        UtilitiesViewModel utilities,
        int roomId)
    {
        var reading = utilities.Readings.FirstOrDefault(r => r.RoomId == roomId);
        if (reading is null)
        {
            return new List<StatementUtilityInput>();
        }

        var hasBill = !string.IsNullOrWhiteSpace(utilities.AttachedFile);
        var billTotal = ParseMoneyOrNumber(utilities.BillTotal);
        var previous = ParseMoneyOrNumber(reading.Previous);
        var current = ParseMoneyOrNumber(reading.Current);
        var consumption = Math.Max(0m, current - previous);
        var totalConsumption = ParseMoneyOrNumber(utilities.TotalUsed);
        if (totalConsumption <= 0m)
        {
            totalConsumption = utilities.Readings.Sum(r =>
            {
                var p = ParseMoneyOrNumber(r.Previous);
                var c = ParseMoneyOrNumber(r.Current);
                return Math.Max(0m, c - p);
            });
        }

        var share = ParseMoneyOrNumber(reading.Share);

        return new List<StatementUtilityInput>
        {
            new StatementUtilityInput(
                UtilityName: string.IsNullOrWhiteSpace(utilities.BillUtility) ? "Electricity" : utilities.BillUtility,
                ProviderName: utilities.Provider,
                AccountNumber: utilities.AccountNumber,
                BillNumber: utilities.BillNumber,
                BillingPeriod: utilities.BillPeriod,
                ProviderBillTotal: billTotal,
                PreviousReading: previous,
                CurrentReading: current,
                TenantConsumption: consumption,
                TotalConsumption: totalConsumption,
                AllocatedShare: share,
                HasAttachedProviderBill: hasBill,
                AttachedFileName: utilities.AttachedFile)
        };
    }

    private string GenerateUniqueNumber(string period, string room, int tenantId)
    {
        var date = DateTime.TryParse(period, Invariant, System.Globalization.DateTimeStyles.None, out var parsed)
            ? parsed
            : DateTime.Today;

        var digits = new string(room.Where(char.IsDigit).ToArray());
        var roomCode = digits.Length > 0
            ? (digits.Length == 1 ? $"0{digits}" : digits)
            : tenantId.ToString("D2", Invariant);

        var baseNumber = $"UL-{date.ToString("yyMM", Invariant)}-R{roomCode}";
        var candidate = baseNumber;
        var suffix = 2;
        while (_records.Any(r => r.Number == candidate))
        {
            candidate = $"{baseNumber}-{suffix}";
            suffix++;
        }

        return candidate;
    }

    private static StoredStatement BuildStoredStatement(
        int id,
        string number,
        StatementCalculationResult calc,
        string unit,
        string? issuedOverride = null)
    {
        var issuedText = issuedOverride ?? calc.GeneratedAt.ToLocalTime().ToString("MMM d, yyyy", Invariant);
        var dueText = calc.DueDate.ToString("MMM d, yyyy", Invariant);
        var safeUnit = string.IsNullOrWhiteSpace(unit) ? "units" : unit;

        var items = new List<StatementItem>
        {
            new StatementItem
            {
                Item = "Monthly rent",
                Detail = calc.BillingPeriod,
                Amount = FormatPeso(calc.Rent)
            }
        };

        foreach (var u in calc.Utilities)
        {
            items.Add(new StatementItem
            {
                Item = u.UtilityName,
                Detail = $"{u.Consumption.ToString("0.##", Invariant)} {safeUnit} · {FormatPeso(u.ProviderBillTotal)} bill",
                Amount = FormatPeso(u.AllocatedShare)
            });
        }

        var refs = calc.Utilities.Select(u => new ProviderRef
        {
            Utility = u.UtilityName,
            Provider = u.ProviderName,
            Account = u.AccountNumber,
            BillNo = u.BillNumber,
            Period = u.BillingPeriod,
            BillTotal = FormatPeso(u.ProviderBillTotal)
        }).ToList();

        var detail = new StatementDetail
        {
            Id = id,
            Number = number,
            Property = calc.PropertyName,
            Address = PropertyAddress,
            Room = calc.RoomName,
            Tenant = calc.TenantName,
            Period = calc.BillingPeriod,
            DueDate = dueText,
            Issued = issuedText,
            PreviousBalance = FormatPeso(calc.PreviousBalance),
            PaymentsReceived = FormatPeso(calc.TotalPayments),
            TotalDue = FormatPeso(calc.AmountDue),
            Items = items,
            Refs = refs
        };

        var row = new StatementRow
        {
            Id = id,
            Room = calc.RoomName,
            Tenant = calc.TenantName,
            Period = calc.BillingPeriod,
            Total = FormatPeso(calc.AmountDue),
            Generated = issuedText
        };

        return new StoredStatement(id, number, calc, detail, row);
    }

    private static StatementDetail BuildEmptyDetail() => new()
    {
        Id = 0,
        Number = "—",
        Property = PropertyName,
        Address = PropertyAddress,
        Room = "—",
        Tenant = "No statements generated yet",
        Period = FakeData.Statements.DefaultPeriod,
        DueDate = "—",
        Issued = "—",
        PreviousBalance = FormatPeso(0m),
        PaymentsReceived = FormatPeso(0m),
        TotalDue = FormatPeso(0m),
        Items = new List<StatementItem>(),
        Refs = new List<ProviderRef>()
    };

    private static StatementDetail CopyDetail(StatementDetail source) => new()
    {
        Id = source.Id,
        Number = source.Number,
        Property = source.Property,
        Address = source.Address,
        Room = source.Room,
        Tenant = source.Tenant,
        Period = source.Period,
        DueDate = source.DueDate,
        Issued = source.Issued,
        PreviousBalance = source.PreviousBalance,
        PaymentsReceived = source.PaymentsReceived,
        TotalDue = source.TotalDue,
        Items = source.Items.Select(i => new StatementItem
        {
            Item = i.Item,
            Detail = i.Detail,
            Amount = i.Amount
        }).ToList(),
        Refs = source.Refs.Select(r => new ProviderRef
        {
            Utility = r.Utility,
            Provider = r.Provider,
            Account = r.Account,
            BillNo = r.BillNo,
            Period = r.Period,
            BillTotal = r.BillTotal
        }).ToList()
    };

    private static decimal ParseMoneyOrNumber(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return 0m;
        }

        var cleaned = text.Replace("₱", "").Replace(",", "").Replace("−", "-").Trim();
        return decimal.TryParse(
            cleaned,
            System.Globalization.NumberStyles.Number,
            Invariant,
            out var value)
            ? value
            : 0m;
    }

    private static string FormatPeso(decimal amount) =>
        "₱" + amount.ToString("N2", Invariant);

    private sealed record FakeTenantProfile(
        int TenantId,
        string Room,
        string Tenant,
        decimal MonthlyRent,
        decimal PreviousBalance,
        int DueDay);

    private sealed record StoredStatement(
        int Id,
        string Number,
        StatementCalculationResult Calculation,
        StatementDetail Detail,
        StatementRow Row);
}
