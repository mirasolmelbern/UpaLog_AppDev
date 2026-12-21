using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using UpaLog.Web.Models.Entities;

namespace UpaLog.Web.Data;

public static class AppClaimTypes
{
    public const string FullName = "full_name";
    public const string LandlordId = "landlord_id";
}

/// <summary>
/// Adds FullName and effective LandlordId claims to the Identity cookie principal.
/// </summary>
public class AppClaimsPrincipalFactory : UserClaimsPrincipalFactory<ApplicationUser, IdentityRole>
{
    public AppClaimsPrincipalFactory(
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager,
        IOptions<IdentityOptions> optionsAccessor)
        : base(userManager, roleManager, optionsAccessor) { }

    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(ApplicationUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);

        if (!string.IsNullOrWhiteSpace(user.FullName))
            identity.AddClaim(new Claim(AppClaimTypes.FullName, user.FullName));

        var effectiveLandlordId = string.IsNullOrWhiteSpace(user.LandlordId)
            ? user.Id
            : user.LandlordId;

        identity.AddClaim(new Claim(AppClaimTypes.LandlordId, effectiveLandlordId));

        return identity;
    }
}
