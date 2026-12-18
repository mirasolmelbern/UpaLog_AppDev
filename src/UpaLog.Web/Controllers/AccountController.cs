using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UpaLog.Web.Models;

namespace UpaLog.Web.Controllers;

[AllowAnonymous]
public class AccountController : Controller
{
    // The username must be a Gmail address: letters, numbers, . _ % + - then @gmail.com
    private static readonly Regex GmailPattern = new(@"^[A-Za-z0-9._%+\-]+@gmail\.com$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private const int MinPasswordLength = 8;

    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToAction("Index", "Home");
        return View(new LoginViewModel { ReturnUrl = returnUrl ?? "" });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginInput input)
    {
        var email = (input.Email ?? "").Trim();
        string? error = null;
        if (!GmailPattern.IsMatch(email))
            error = "Enter your Gmail address. It must end in @gmail.com.";
        else if (string.IsNullOrEmpty(input.Password))
            error = "Enter your password.";
        else if (input.Password.Length < MinPasswordLength)
            error = $"Your password must be at least {MinPasswordLength} characters.";

        if (error is not null)
            return View(new LoginViewModel { Email = email, ReturnUrl = input.ReturnUrl ?? "", Error = error });

        // FR-15 (person 1): check the password against the user's stored hash with ASP.NET Core Identity here.
        // Until the database exists, any Gmail address with a password of 8+ characters is accepted,
        // but nobody gets past the login page without both.
        var claims = new List<Claim>
        {
            new(ClaimTypes.Name, email),
            new(ClaimTypes.Email, email),
            new(ClaimTypes.Role, "Landlord"),   // later: read the real role (Landlord or Caretaker) from the user record
        };
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity),
            new AuthenticationProperties { IsPersistent = input.RememberMe });

        if (!string.IsNullOrEmpty(input.ReturnUrl) && Url.IsLocalUrl(input.ReturnUrl)) return LocalRedirect(input.ReturnUrl);
        return RedirectToAction("Index", "Home");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction(nameof(Login));
    }
}
