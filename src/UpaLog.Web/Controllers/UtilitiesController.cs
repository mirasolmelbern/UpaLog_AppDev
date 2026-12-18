using Microsoft.AspNetCore.Mvc;
using UpaLog.Web.Models;
using UpaLog.Web.Services;

namespace UpaLog.Web.Controllers;

public class UtilitiesController : Controller
{
    private readonly IUtilityService _utilities;
    public UtilitiesController(IUtilityService utilities) => _utilities = utilities;

    public IActionResult Index() => View(_utilities.Get());

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Confirm(BillInput input)
    {
        // Readings are posted as Reading-<roomId>. FR-16: refuse to confirm without an attached bill.
        var readings = Request.Form
            .Where(f => f.Key.StartsWith("Reading-") && decimal.TryParse(f.Value.ToString(), out _))
            .ToDictionary(f => int.Parse(f.Key["Reading-".Length..]), f => decimal.Parse(f.Value.ToString()));
        _utilities.ConfirmSplit(input, readings);
        TempData["Flash"] = "Split confirmed.";
        return RedirectToAction(nameof(Index));
    }
}
