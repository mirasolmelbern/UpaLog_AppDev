using UpaLog.Web.Models;

namespace UpaLog.Web.Services;

public interface IRoomService
{
    RoomsViewModel List(string? query, string? filter);
    RoomDetailViewModel? Get(int id);
    void Create(NewRoomInput input);
    void RecordPayment(PaymentInput input);
    MoveOutViewModel? GetMoveOut(int id);
    void MoveOut(MoveOutInput input);
}
