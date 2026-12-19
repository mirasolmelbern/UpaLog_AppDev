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

    private readonly UtilityCalculationService _calculator = new();

    private UtilitiesViewModel _data = Copy(FakeData.Utilities);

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

            _data.AttachedFile = Path.GetFileName(
                bill.BillFile!.FileName);

            _data.AttachedSize =
                (bill.BillFile.Length / 1024.0).ToString("N0") + " KB";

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
                FileName = _data.AttachedFile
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
                FileName = b.FileName
            }).ToList()
        };
    }
}


public class FakeStatementService : IStatementService
{
    public StatementsViewModel Get(int? id) => FakeData.Statements;
    public int Generate(StatementRequest request) => 1;
}
