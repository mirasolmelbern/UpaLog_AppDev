using System.ComponentModel.DataAnnotations;

namespace UpaLog.Web.Models.Entities;

public class MoveOut
{
    public int Id { get; set; }

    public int TenantId { get; set; }

    public int RoomId { get; set; }

    public DateOnly MoveOutDate { get; set; }

    /// <summary>Total unpaid charges at move-out, in whole centavos.</summary>
    [Range(0, long.MaxValue)]
    public long UnpaidBalanceCentavos { get; set; }

    /// <summary>Advance rent applied to unpaid balance, in whole centavos.</summary>
    [Range(0, long.MaxValue)]
    public long AdvanceAppliedCentavos { get; set; }

    /// <summary>Security deposit held at move-in, in whole centavos.</summary>
    [Range(0, long.MaxValue)]
    public long DepositHeldCentavos { get; set; }

    /// <summary>Portion of deposit applied to unpaid balance, in whole centavos.</summary>
    [Range(0, long.MaxValue)]
    public long DepositAppliedCentavos { get; set; }

    /// <summary>Repair or damage deductions, in whole centavos.</summary>
    [Range(0, long.MaxValue)]
    public long DeductionsCentavos { get; set; }

    [MaxLength(500)]
    public string? DeductionReason { get; set; }

    /// <summary>Net refund due to the tenant, in whole centavos.</summary>
    [Range(0, long.MaxValue)]
    public long RefundAmountCentavos { get; set; }

    /// <summary>Net remaining balance still owed by the tenant (if any), in whole centavos.</summary>
    [Range(0, long.MaxValue)]
    public long RemainingBalanceCentavos { get; set; }

    [Required, MaxLength(30)]
    public string RefundMethod { get; set; } = "Cash";

    [Required]
    public string ProcessedByUserId { get; set; } = "";

    public DateTime ProcessedAtUtc { get; set; } = DateTime.UtcNow;

    public Tenant Tenant { get; set; } = null!;
    public Room Room { get; set; } = null!;
    public ApplicationUser ProcessedByUser { get; set; } = null!;
}
