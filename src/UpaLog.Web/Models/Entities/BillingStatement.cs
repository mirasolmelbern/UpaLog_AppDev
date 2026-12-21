using System.ComponentModel.DataAnnotations;

namespace UpaLog.Web.Models.Entities;

public class BillingStatement
{
    public int Id { get; set; }

    public int TenantId { get; set; }

    public int RoomId { get; set; }

    [Required, MaxLength(50)]
    public string StatementNumber { get; set; } = "";

    [Required, MaxLength(50)]
    public string BillingPeriod { get; set; } = "";

    public DateOnly DueDate { get; set; }

    public DateOnly IssuedDate { get; set; }

    /// <summary>Unpaid balance carried forward, in whole centavos.</summary>
    public long PreviousBalanceCentavos { get; set; }

    /// <summary>Total new charges for this period, in whole centavos.</summary>
    public long CurrentChargesCentavos { get; set; }

    /// <summary>Payments received during this period, in whole centavos.</summary>
    public long PaymentsReceivedCentavos { get; set; }

    /// <summary>Total amount due on this statement, in whole centavos.</summary>
    public long TotalDueCentavos { get; set; }

    public string? GeneratedByUserId { get; set; }

    public DateTime GeneratedAtUtc { get; set; } = DateTime.UtcNow;

    public Tenant Tenant { get; set; } = null!;
    public Room Room { get; set; } = null!;
    public ApplicationUser? GeneratedByUser { get; set; }
}
