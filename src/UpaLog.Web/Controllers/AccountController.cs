using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using UpaLog.Web.Data;
using UpaLog.Web.Models;
using UpaLog.Web.Models.Entities;

namespace UpaLog.Web.Controllers;

[AllowAnonymous]
public class AccountController : Controller
{
    // The username must be a Gmail address: letters, numbers, . _ % + - then @gmail.com
    private static readonly Regex GmailPattern = new(@"^[A-Za-z0-9._%+\-]+@gmail\.com$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private const int MinPasswordLength = 8;

    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly IConfiguration _config;
    private readonly IHostEnvironment _env;

    public AccountController(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        IConfiguration config,
        IHostEnvironment env)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _config = config;
        _env = env;
    }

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
        var returnUrl = input.ReturnUrl ?? "";
        string? error = null;

        if (!GmailPattern.IsMatch(email))
            error = "Enter your Gmail address. It must end in @gmail.com.";
        else if (string.IsNullOrEmpty(input.Password))
            error = "Enter your password.";
        else if (input.Password.Length < MinPasswordLength)
            error = $"Your password must be at least {MinPasswordLength} characters.";

        if (error is not null)
            return View(new LoginViewModel { Email = email, ReturnUrl = returnUrl, Error = error, RememberMe = input.RememberMe });

        // Development-only fallback when no PostgreSQL connection string is configured so teammates aren't blocked.
        var hasConnectionString = !string.IsNullOrWhiteSpace(_config.GetConnectionString("DefaultConnection"));
        if (!hasConnectionString && _env.IsDevelopment())
        {
            var claims = new List<Claim>
            {
                new(ClaimTypes.Name, email),
                new(ClaimTypes.Email, email),
                new(ClaimTypes.Role, AppRoles.Landlord),
            };
            var identity = new ClaimsIdentity(claims, IdentityConstants.ApplicationScheme);
            await HttpContext.SignInAsync(
                IdentityConstants.ApplicationScheme,
                new ClaimsPrincipal(identity),
                new AuthenticationProperties { IsPersistent = input.RememberMe });

            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)) return LocalRedirect(returnUrl);
            return RedirectToAction("Index", "Home");
        }

        // Real ASP.NET Core Identity sign-in (FR-15)
        var user = await _userManager.FindByEmailAsync(email);
        if (user is null)
        {
            return View(new LoginViewModel
            {
                Email = email,
                ReturnUrl = returnUrl,
                Error = "Invalid Gmail address or password.",
                RememberMe = input.RememberMe
            });
        }

        if (!user.IsActive)
        {
            return View(new LoginViewModel
            {
                Email = email,
                ReturnUrl = returnUrl,
                Error = "This account has been deactivated. Contact your landlord.",
                RememberMe = input.RememberMe
            });
        }

        var result = await _signInManager.PasswordSignInAsync(
            user,
            input.Password,
            isPersistent: input.RememberMe,
            lockoutOnFailure: true);

        if (result.Succeeded)
        {
            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)) return LocalRedirect(returnUrl);
            return RedirectToAction("Index", "Home");
        }

        var signInError = result.IsLockedOut
            ? "Too many failed sign-in attempts. Your account is locked for 5 minutes."
            : "Invalid Gmail address or password.";

        return View(new LoginViewModel
        {
            Email = email,
            ReturnUrl = returnUrl,
            Error = signInError,
            RememberMe = input.RememberMe
        });
    }

    [HttpGet]
    public IActionResult AccessDenied()
    {
        if (User.Identity?.IsAuthenticated != true)
            return RedirectToAction(nameof(Login));

        TempData["Flash"] = "Only landlords can access that page.";
        return RedirectToAction("Index", "Home");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await _signInManager.SignOutAsync();
        return RedirectToAction(nameof(Login));
    }
}
