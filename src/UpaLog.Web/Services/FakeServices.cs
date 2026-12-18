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
    public UtilitiesViewModel Get() => FakeData.Utilities;
    public void ConfirmSplit(BillInput bill, IDictionary<int, decimal> readings) { }
}

public class FakeStatementService : IStatementService
{
    public StatementsViewModel Get(int? id) => FakeData.Statements;
    public int Generate(StatementRequest request) => 1;
}
