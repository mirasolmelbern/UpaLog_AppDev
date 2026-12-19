using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using UpaLog.Web.Services;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllersWithViews();

// Sign-in cookie. Every page needs it except the ones marked [AllowAnonymous] (the login page).
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.LoginPath = "/Account/Login";
        o.AccessDeniedPath = "/Account/Login";
        o.Cookie.Name = "UpaLog.Auth";
        o.Cookie.HttpOnly = true;
        o.ExpireTimeSpan = TimeSpan.FromHours(8);
        o.SlidingExpiration = true;
    });
builder.Services.AddAuthorization(o =>
    o.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

// UI phase: fake data. When the database is ready, swap each Fake* for its EF Core version, one line each.
builder.Services.AddSingleton<IUtilityFileStorageService, UtilityFileStorageService>();
builder.Services.AddSingleton<UtilityCalculationService>();
builder.Services.AddSingleton<StatementCalculationService>();
builder.Services.AddSingleton<StatementPdfService>();
builder.Services.AddSingleton<IDashboardService, FakeDashboardService>();
builder.Services.AddSingleton<IRoomService, FakeRoomService>();
builder.Services.AddSingleton<IUtilityService, FakeUtilityService>();
builder.Services.AddSingleton<IStatementService, FakeStatementService>();

var app = builder.Build();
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
