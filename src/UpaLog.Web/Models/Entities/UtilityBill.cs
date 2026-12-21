using System.ComponentModel.DataAnnotations;

namespace UpaLog.Web.Models.Entities;

public class UtilityBill
{
    public int Id { get; set; }

    public int PropertyId { get; set; }

    [Required, MaxLength(30)]
    public string UtilityType { get; set; } = "";

    [Required, MaxLength(100)]
    public string Provider { get; set; } = "";

    [Required, MaxLength(100)]
    public string AccountNumber { get; set; } = "";

    [Required, MaxLength(100)]
    public string BillNumber { get; set; } = "";

    [Required, MaxLength(100)]
    public string BillPeriod { get; set; } = "";

    /// <summary>Total provider bill amount in whole centavos.</summary>
    [Range(0, long.MaxValue)]
    public long TotalAmountCentavos { get; set; }

    public DateOnly DueDate { get; set; }

    [Required, MaxLength(20)]
    public string Unit { get; set; } = "kWh";

    [MaxLength(255)]
    public string? AttachmentFileName { get; set; }

    [MaxLength(500)]
    public string? AttachmentFilePath { get; set; }

    public long? AttachmentSizeBytes { get; set; }

    public bool IsSplitConfirmed { get; set; }

    public DateTime? ConfirmedAtUtc { get; set; }

    public string? CreatedByUserId { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public Property Property { get; set; } = null!;
    public ApplicationUser? CreatedByUser { get; set; }
    public ICollection<MeterReading> MeterReadings { get; set; } = new List<MeterReading>();
    public ICollection<Charge> Charges { get; set; } = new List<Charge>();
}
