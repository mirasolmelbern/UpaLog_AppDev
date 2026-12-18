using UpaLog.Web.Models;

namespace UpaLog.Web.Services;

public interface IUtilityService
{
    UtilitiesViewModel Get();
    void ConfirmSplit(BillInput bill, IDictionary<int, decimal> readings);
}
