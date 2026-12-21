using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UpaLog.Web.Data;
using UpaLog.Web.Models;
using UpaLog.Web.Services;

namespace UpaLog.Web.Controllers;

/// <summary>
/// Rooms list, room detail, payments, receipts and move-out.
/// Actions only check input, call IRoomService and return a view; calculations live in the service (RoomRules).
/// Both roles can view rooms, record payments, open receipts and copy reminders.
/// Adding/editing/archiving rooms (this sets the rent), adding tenants and move-out are landlord-only (FR-15),
/// enforced here, not only hidden in the views.
/// </summary>
public class RoomsController : Controller
{
    private const string Landlord = "Landlord";
    private readonly IRoomService _rooms;
    public RoomsController(IRoomService rooms) => _rooms = rooms;

    private string CurrentUser => User.Identity?.Name ?? "Unknown";

    // ---------- Rooms list ----------

    public IActionResult Index(string? q, string? filter) => View(_rooms.List(q, filter));

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = Landlord)]
    public IActionResult Create(NewRoomInput input)
    {
        if (ModelState.IsValid)
        {
            var result = _rooms.Create(input);
            if (result.Ok)
            {
                TempData["Flash"] = $"{input.RoomNumber.Trim()} was added.";
                return RedirectToAction(nameof(Details), new { id = result.Id });
            }
            ModelState.AddModelError(result.Field ?? "", result.Error!);
        }
        var vm = _rooms.List(null, null);
        vm.NewRoom = input;
        vm.AddRoomOpen = true;
        return View(nameof(Index), vm);
    }

    // ---------- Room detail ----------

    public IActionResult Details(int id)
    {
        var room = _rooms.Get(id);
        if (room is null) return NotFound();
        if (TempData["SavedPaymentId"] is int saved) room.SavedPaymentId = saved;
        return View(room);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = Landlord)]
    public IActionResult Edit(EditRoomInput input)
    {
        if (ModelState.IsValid)
        {
            var result = _rooms.Update(input);
            if (result.Ok)
            {
                TempData["Flash"] = "Room saved.";
                return RedirectToAction(nameof(Details), new { id = input.RoomId });
            }
            if (result.Error == "Room not found.") return NotFound();
            ModelState.AddModelError(result.Field ?? "", result.Error!);
        }
        return DetailsWith(input.RoomId, vm => { vm.EditRoom = input; vm.EditOpen = true; });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = Landlord)]
    public IActionResult Archive(int id)
    {
        var result = _rooms.Archive(id);
        TempData["Flash"] = result.Ok ? "Room archived. It no longer shows in the list." : result.Error;
        return result.Ok ? RedirectToAction(nameof(Index)) : RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = Landlord)]
    public IActionResult AddTenant(NewTenantInput input)
    {
        if (ModelState.IsValid)
        {
            var result = _rooms.AddTenant(input);
            if (result.Ok)
            {
                TempData["Flash"] = $"{input.Name.Trim()} moved in.";
                return RedirectToAction(nameof(Details), new { id = input.RoomId });
            }
            ModelState.AddModelError(result.Field ?? "", result.Error!);
        }
        return DetailsWith(input.RoomId, vm => vm.NewTenant = input);
    }

    // ---------- Payments and receipts ----------

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult RecordPayment(PaymentInput input)
    {
        string question = "";
        if (ModelState.IsValid)
        {
            var result = _rooms.RecordPayment(input, CurrentUser);
            switch (result.Outcome)
            {
                case PaymentOutcome.Saved:
                    TempData["Flash"] = "Payment saved. The balance is updated.";
                    TempData["SavedPaymentId"] = result.PaymentId;
                    return RedirectToAction(nameof(Details), new { id = input.RoomId });
                case PaymentOutcome.NeedsAdvanceConfirmation:
                    question = $"{result.Balance} pays the balance and {result.Extra} is added to the advance.";
                    break;
                default:
                    ModelState.AddModelError(result.Field ?? "", result.Error!);
                    break;
            }
        }
        input.ExtraAsAdvance = false;
        return DetailsWith(input.RoomId, vm => { vm.Payment = input; vm.AdvanceQuestion = question; });
    }

    // GET /Rooms/Receipt/5: print-ready receipt; "Download PDF" saves it through the browser's print dialog.
    public IActionResult Receipt(int id)
    {
        var receipt = _rooms.GetReceipt(id);
        return receipt is null ? NotFound() : View(receipt);
    }

    // ---------- Move-out ----------

    [HttpGet, Authorize(Roles = AppRoles.Landlord)]
    public IActionResult MoveOut(int id)
    {
        var summary = _rooms.GetMoveOut(id);
        return summary is null ? NotFound() : View(summary);
    }

    /// <summary>"Update settlement" posts step=preview to recalculate with the deductions typed; "Confirm move-out" posts step=confirm.</summary>
    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = AppRoles.Landlord)]
    public IActionResult MoveOut(MoveOutInput input, string? step)
    {
        var deductions = ModelState.IsValid && input.Deductions is > 0 ? input.Deductions.Value : 0m;
        var vm = _rooms.GetMoveOut(input.RoomId, deductions);
        if (vm is null) return NotFound();
        vm.Form = input;
        if (step != "confirm" || !ModelState.IsValid) return View(vm);

        var result = _rooms.MoveOut(input);
        if (!result.Ok)
        {
            ModelState.AddModelError(result.Field ?? "", result.Error!);
            return View(vm);
        }
        TempData["Flash"] = vm.TenantOwes.Length > 0
            ? $"{vm.Tenant} moved out. They still owe {vm.TenantOwes}. {vm.Number} is now vacant."
            : $"{vm.Tenant} moved out. Return {vm.RefundDue} from the deposit. {vm.Number} is now vacant.";
        return RedirectToAction(nameof(Details), new { id = input.RoomId });
    }

    private IActionResult DetailsWith(int id, Action<RoomDetailViewModel> change)
    {
        var vm = _rooms.Get(id);
        if (vm is null) return NotFound();
        change(vm);
        return View(nameof(Details), vm);
    }
}
