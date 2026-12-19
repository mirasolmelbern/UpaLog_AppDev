using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using UpaLog.Web.Models.Entities;

namespace UpaLog.Web.Data;

/// <summary>
/// Enforces that both UserName and Email are valid @gmail.com addresses.
/// </summary>
public class GmailUserValidator : IUserValidator<ApplicationUser>
{
    private static readonly Regex GmailPattern = new(
        @"^[A-Za-z0-9._%+\-]+@gmail\.com$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public Task<IdentityResult> ValidateAsync(UserManager<ApplicationUser> manager, ApplicationUser user)
    {
        var errors = new List<IdentityError>();

        if (string.IsNullOrWhiteSpace(user.UserName) || !GmailPattern.IsMatch(user.UserName.Trim()))
        {
            errors.Add(new IdentityError
            {
                Code = "InvalidGmailUserName",
                Description = "Username must be a Gmail address ending in @gmail.com."
            });
        }

        if (string.IsNullOrWhiteSpace(user.Email) || !GmailPattern.IsMatch(user.Email.Trim()))
        {
            errors.Add(new IdentityError
            {
                Code = "InvalidGmailEmail",
                Description = "Email must be a Gmail address ending in @gmail.com."
            });
        }

        return Task.FromResult(errors.Count == 0
            ? IdentityResult.Success
            : IdentityResult.Failed(errors.ToArray()));
    }
}
