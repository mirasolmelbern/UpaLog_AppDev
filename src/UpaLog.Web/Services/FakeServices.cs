using UpaLog.Web.Models;

namespace UpaLog.Web.Services;

// UI-phase implementations. Replace each with an EF Core class and change the matching line in Program.cs.
public class FakeDashboardService : IDashboardService { public DashboardViewModel Get() => FakeData.Dashboard; }

// FakeRoomService is in FakeRoomService.cs (it keeps changes in memory).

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
