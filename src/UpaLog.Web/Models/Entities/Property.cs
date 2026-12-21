using System.ComponentModel.DataAnnotations;

namespace UpaLog.Web.Models.Entities;

public class Property
{
    public int Id { get; set; }

    [Required]
    public string LandlordId { get; set; } = "";

    [Required, MaxLength(150)]
    public string Name { get; set; } = "";

    [Required, MaxLength(300)]
    public string Address { get; set; } = "";

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public ApplicationUser Landlord { get; set; } = null!;
    public ICollection<Room> Rooms { get; set; } = new List<Room>();
    public ICollection<UtilityBill> UtilityBills { get; set; } = new List<UtilityBill>();
}
