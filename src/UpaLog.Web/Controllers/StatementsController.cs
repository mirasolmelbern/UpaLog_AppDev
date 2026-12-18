using Microsoft.AspNetCore.Mvc;
using UpaLog.Web.Models;
using UpaLog.Web.Services;

namespace UpaLog.Web.Controllers;

public class StatementsController : Controller
{
    private readonly IStatementService _statements;
    public StatementsController(IStatementService statements) => _statements = statements;

    public IActionResult Index(int? id) => View(_statements.Get(id));

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Generate(StatementRequest request)
    {
        var id = _statements.Generate(request);
        TempData["Flash"] = "Statement generated.";
        return RedirectToAction(nameof(Index), new { id });
    }

    public IActionResult Download(int id) => Content("PDF statements are not built yet (FR-19).");
}
