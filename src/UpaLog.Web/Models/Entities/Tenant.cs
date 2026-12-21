using System.ComponentModel.DataAnnotations;

namespace UpaLog.Web.Models.Entities;

public class Tenant
{
    public int Id { get; set; }

    public int RoomId { get; set; }

    [Required, MaxLength(150)]
    public string FullName { get; set; } = "";

    [Required, MaxLength(30)]
    public string ContactNumber { get; set; } = "";

    public DateOnly MoveInDate { get; set; }

    public DateOnly? MoveOutDate { get; set; }

    /// <summary>Advance rent paid at move-in, in whole centavos.</summary>
    [Range(0, long.MaxValue)]
    public long AdvanceCentavos { get; set; }

    /// <summary>Security deposit held, in whole centavos.</summary>
    [Range(0, long.MaxValue)]
    public long DepositCentavos { get; set; }

    public bool IsActive { get; set; } = true;

    public Room Room { get; set; } = null!;
    public ICollection<Charge> Charges { get; set; } = new List<Charge>();
    public ICollection<Payment> Payments { get; set; } = new List<Payment>();
    public ICollection<BillingStatement> BillingStatements { get; set; } = new List<BillingStatement>();
    public MoveOut? MoveOut { get; set; }
}
