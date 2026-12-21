using System.ComponentModel.DataAnnotations;

namespace UpaLog.Web.Models.Entities;

public class MeterReading
{
    public int Id { get; set; }

    public int RoomId { get; set; }

    public int UtilityBillId { get; set; }

    public decimal PreviousReading { get; set; }

    public decimal CurrentReading { get; set; }

    public decimal Consumption { get; set; }

    /// <summary>Room's computed share of the utility bill, in whole centavos.</summary>
    [Range(0, long.MaxValue)]
    public long ShareCentavos { get; set; }

    public DateTime RecordedAtUtc { get; set; } = DateTime.UtcNow;

    public Room Room { get; set; } = null!;
    public UtilityBill UtilityBill { get; set; } = null!;
}
