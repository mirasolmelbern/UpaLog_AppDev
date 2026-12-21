using System.ComponentModel.DataAnnotations;

namespace UpaLog.Web.Models.Entities;

public class Charge
{
    public int Id { get; set; }

    public int RoomId { get; set; }

    public int TenantId { get; set; }

    /// <summary>Optional link to the provider utility bill that generated this charge.</summary>
    public int? UtilityBillId { get; set; }

    [Required, MaxLength(30)]
    public string ChargeType { get; set; } = "";

    [Required, MaxLength(50)]
    public string BillingPeriod { get; set; } = "";

    [MaxLength(300)]
    public string? Description { get; set; }

    /// <summary>Charge amount in whole centavos.</summary>
    [Range(0, long.MaxValue)]
    public long AmountCentavos { get; set; }

    public DateOnly DueDate { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public Room Room { get; set; } = null!;
    public Tenant Tenant { get; set; } = null!;
    public UtilityBill? UtilityBill { get; set; }
    public ICollection<PaymentAllocation> PaymentAllocations { get; set; } = new List<PaymentAllocation>();
}
