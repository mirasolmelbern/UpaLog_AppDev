using UpaLog.Web.Models;

namespace UpaLog.Web.Services;

public interface IStatementService
{
    StatementsViewModel Get(int? id);
    int Generate(StatementRequest request);
    StatementCalculationResult? GetCalculationResult(int id) => null;
}
