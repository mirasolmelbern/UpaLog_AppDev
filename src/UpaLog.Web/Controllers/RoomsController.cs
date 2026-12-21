using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UpaLog.Web.Data;
using UpaLog.Web.Models;
using UpaLog.Web.Services;

namespace UpaLog.Web.Controllers;

public class RoomsController : Controller
{
    private readonly IRoomService _rooms;
    public RoomsController(IRoomService rooms) => _rooms = rooms;

    public IActionResult Index(string? q, string? filter) => View(_rooms.List(q, filter));

    public IActionResult Details(int id)
    {
        var room = _rooms.Get(id);
        return room is null ? NotFound() : View(room);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Create(NewRoomInput input)
    {
        _rooms.Create(input);
        TempData["Flash"] = $"{input.RoomNumber} was added.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult RecordPayment(PaymentInput input)
    {
        _rooms.RecordPayment(input);
        TempData["Flash"] = "Payment saved.";
        return RedirectToAction(nameof(Details), new { id = input.RoomId });
    }

    [HttpGet, Authorize(Roles = AppRoles.Landlord)]
    public IActionResult MoveOut(int id)
    {
        var summary = _rooms.GetMoveOut(id);
        return summary is null ? NotFound() : View(summary);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = AppRoles.Landlord)]
    public IActionResult MoveOut(MoveOutInput input)
    {
        _rooms.MoveOut(input);
        TempData["Flash"] = "Tenant moved out. The room is now vacant.";
        return RedirectToAction(nameof(Index));
    }

    public IActionResult Receipt(int id) => Content("PDF receipts are not built yet (FR-05).");
}
