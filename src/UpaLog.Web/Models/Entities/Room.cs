using System.ComponentModel.DataAnnotations;

namespace UpaLog.Web.Models.Entities;

public class Room
{
    public int Id { get; set; }

    public int PropertyId { get; set; }

    [Required, MaxLength(50)]
    public string RoomNumber { get; set; } = "";

    /// <summary>Monthly rent stored in whole centavos (e.g., ₱4,500.00 = 450000).</summary>
    [Range(0, long.MaxValue)]
    public long MonthlyRentCentavos { get; set; }

    /// <summary>Day of the month rent is due (1 to 28, valid in every calendar month).</summary>
    [Range(1, 28)]
    public int DueDay { get; set; }

    public bool IsOccupied { get; set; }

    public bool IsArchived { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public Property Property { get; set; } = null!;
    public ICollection<Tenant> Tenants { get; set; } = new List<Tenant>();
    public ICollection<Charge> Charges { get; set; } = new List<Charge>();
    public ICollection<MeterReading> MeterReadings { get; set; } = new List<MeterReading>();
}
