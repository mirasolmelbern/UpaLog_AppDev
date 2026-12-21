using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace UpaLog.Web.Models.Entities;

public class ApplicationUser : IdentityUser
{
    [MaxLength(150)]
    public string FullName { get; set; } = "";

    /// <summary>
    /// Null for Landlord accounts; references the owning Landlord's Id for Caretaker accounts.
    /// </summary>
    public string? LandlordId { get; set; }

    public bool IsActive { get; set; } = true;

    public ApplicationUser? Landlord { get; set; }
    public ICollection<ApplicationUser> Caretakers { get; set; } = new List<ApplicationUser>();
    public ICollection<Property> Properties { get; set; } = new List<Property>();
}
