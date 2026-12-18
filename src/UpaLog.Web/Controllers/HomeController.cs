using Microsoft.AspNetCore.Mvc;
using UpaLog.Web.Services;

namespace UpaLog.Web.Controllers;

public class HomeController : Controller
{
    private readonly IDashboardService _dashboard;
    public HomeController(IDashboardService dashboard) => _dashboard = dashboard;

    public IActionResult Index() => View(_dashboard.Get());
}
