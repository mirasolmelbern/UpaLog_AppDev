using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using UpaLog.Web.Data;
using UpaLog.Web.Models.Entities;
using UpaLog.Web.Services;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllersWithViews();

// PostgreSQL via EF Core. ConnectionStrings:DefaultConnection is set via dotnet user-secrets (never committed).
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

// ASP.NET Core Identity with Landlord/Caretaker roles, Gmail-only usernames/emails, 8-char password, and lockout policy.
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
    {
        options.Password.RequiredLength = 8;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.AllowedForNewUsers = true;
        options.User.RequireUniqueEmail = true;
        options.User.AllowedUserNameCharacters =
            "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-._@+%";
    })
    .AddEntityFrameworkStores<AppDbContext>()
    .AddDefaultTokenProviders()
    .AddUserValidator<GmailUserValidator>()
    .AddClaimsPrincipalFactory<AppClaimsPrincipalFactory>();

// Sign-in cookie. Every page needs it except the ones marked [AllowAnonymous] (the login page).
builder.Services.ConfigureApplicationCookie(o =>
{
    o.LoginPath = "/Account/Login";
    o.AccessDeniedPath = "/Account/AccessDenied";
    o.Cookie.Name = "UpaLog.Auth";
    o.Cookie.HttpOnly = true;
    o.ExpireTimeSpan = TimeSpan.FromHours(8);
    o.SlidingExpiration = true;
});

builder.Services.AddAuthorization(o =>
    o.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

// Utilities and statements helpers
builder.Services.AddSingleton<IUtilityFileStorageService, UtilityFileStorageService>();
builder.Services.AddSingleton<UtilityCalculationService>();
builder.Services.AddSingleton<StatementCalculationService>();
builder.Services.AddSingleton<StatementPdfService>();

builder.Services.AddHttpContextAccessor();

var hasDefaultConnection = !string.IsNullOrWhiteSpace(
    builder.Configuration.GetConnectionString("DefaultConnection"));

if (hasDefaultConnection)
{
    builder.Services.AddScoped<IDashboardService, EfDashboardService>();
    builder.Services.AddScoped<IRoomService, EfRoomService>();
    builder.Services.AddScoped<IUtilityService, EfUtilityService>();
    builder.Services.AddScoped<IStatementService, EfStatementService>();
}
else if (builder.Environment.IsDevelopment())
{
    builder.Services.AddSingleton<IDashboardService, FakeDashboardService>();
    builder.Services.AddSingleton<IRoomService, FakeRoomService>();
    builder.Services.AddSingleton<IUtilityService, FakeUtilityService>();
    builder.Services.AddSingleton<IStatementService, FakeStatementService>();
}
else
{
    throw new InvalidOperationException(
        "ConnectionStrings:DefaultConnection must be configured outside Development.");
}

var app = builder.Build();
  
await DbSeeder.SeedAsync(app.Services, app.Configuration, app.Environment, app.Logger);

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}
app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllerRoute(name: "default", pattern: "{controller=Account}/{action=Login}/{id?}");
app.Run();
