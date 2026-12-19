using System.ComponentModel.DataAnnotations;

namespace UpaLog.Web.Models.Entities;

public class Payment
{
    public int Id { get; set; }

    public int RoomId { get; set; }

    public int TenantId { get; set; }

    [Required]
    public string RecordedByUserId { get; set; } = "";

    /// <summary>Payment amount in whole centavos.</summary>
    [Range(1, long.MaxValue)]
    public long AmountCentavos { get; set; }

    public DateOnly PaymentDate { get; set; }

    [Required, MaxLength(30)]
    public string Method { get; set; } = "Cash";

    [MaxLength(100)]
    public string? ReferenceNumber { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public Room Room { get; set; } = null!;
    public Tenant Tenant { get; set; } = null!;
    public ApplicationUser RecordedByUser { get; set; } = null!;
    public ICollection<PaymentAllocation> Allocations { get; set; } = new List<PaymentAllocation>();
}
