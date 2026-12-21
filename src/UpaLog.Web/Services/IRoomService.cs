using UpaLog.Web.Models;

namespace UpaLog.Web.Services;

/// <summary>
/// Rooms, Room detail, payments, receipts and move-out (FR-01, 02, 04, 05, 10, 11, 13, 14).
/// FakeRoomService keeps the data in memory; the EF Core version replaces it in Program.cs.
/// The real version must filter by the signed-in landlord and save each change in one transaction.
/// Calculations live in RoomRules so both versions share them.
/// </summary>
public interface IRoomService
{
    RoomsViewModel List(string? query, string? filter);
    RoomDetailViewModel? Get(int id);

    ServiceResult Create(NewRoomInput input);
    ServiceResult Update(EditRoomInput input);
    ServiceResult Archive(int id);
    ServiceResult AddTenant(NewTenantInput input);

    /// <param name="recordedBy">The signed-in user (later: the user id).</param>
    PaymentResult RecordPayment(PaymentInput input, string recordedBy);
    ReceiptViewModel? GetReceipt(int paymentId);

    /// <param name="deductions">Pesos typed on the move-out form, for the settlement preview.</param>
    MoveOutViewModel? GetMoveOut(int id, decimal deductions = 0);
    ServiceResult MoveOut(MoveOutInput input);
}

/// <summary>Ok, or the message to show (spec section 8). Field names the input property the message belongs to.</summary>
public record ServiceResult(bool Ok, string? Error = null, string? Field = null, int? Id = null)
{
    public static ServiceResult Success(int? id = null) => new(true, Id: id);
    public static ServiceResult Fail(string error, string? field = null) => new(false, error, field);
}

public enum PaymentOutcome { Saved, NeedsAdvanceConfirmation, Failed }

/// <summary>Extra is the display amount above the balance, for "Record the extra as advance?".</summary>
public record PaymentResult(PaymentOutcome Outcome, int? PaymentId = null, string? Extra = null, string? Balance = null,
                            string? Error = null, string? Field = null);
