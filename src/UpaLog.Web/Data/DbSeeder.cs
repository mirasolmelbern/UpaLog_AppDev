using Microsoft.AspNetCore.Identity;
using UpaLog.Web.Models.Entities;

namespace UpaLog.Web.Data;

public static class AppRoles
{
    public const string Landlord = "Landlord";
    public const string Caretaker = "Caretaker";
}

public static class DbSeeder
{
    private const string DemoLandlordEmail = "rosario.aquino@gmail.com";
    private const string DemoCaretakerEmail = "ramon.cruz@gmail.com";

    // Used ONLY when ASPNETCORE_ENVIRONMENT == Development and no Seed:*Password user-secret is set.
    private const string DevFallbackLandlordPassword = "Landlord@2026";
    private const string DevFallbackCaretakerPassword = "Caretaker@2026";

    public static async Task SeedAsync(
        IServiceProvider services,
        IConfiguration config,
        IHostEnvironment env,
        ILogger logger)
    {
        var connectionString = config.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            logger.LogInformation("ConnectionStrings:DefaultConnection is not configured. Skipping Identity role/account seeding.");
            return;
        }

        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        try
        {
            if (!await db.Database.CanConnectAsync())
            {
                logger.LogWarning("Cannot connect to PostgreSQL database. Skipping Identity seeding.");
                return;
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Database connectivity check failed. Skipping Identity seeding.");
            return;
        }

        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        try
        {
            foreach (var role in new[] { AppRoles.Landlord, AppRoles.Caretaker })
            {
                if (!await roleManager.RoleExistsAsync(role))
                {
                    var roleResult = await roleManager.CreateAsync(new IdentityRole(role));
                    if (!roleResult.Succeeded)
                    {
                        logger.LogWarning("Failed to create role {Role}: {Errors}",
                            role, string.Join(", ", roleResult.Errors.Select(e => e.Description)));
                    }
                }
            }

            var landlordPassword = ResolveSeedPassword(config["Seed:LandlordPassword"], DevFallbackLandlordPassword, env);
            var caretakerPassword = ResolveSeedPassword(config["Seed:CaretakerPassword"], DevFallbackCaretakerPassword, env);

            var landlord = await EnsureUserAsync(
                userManager,
                logger,
                email: DemoLandlordEmail,
                fullName: "Rosario Aquino",
                role: AppRoles.Landlord,
                landlordId: null,
                password: landlordPassword);

            if (landlord is not null)
            {
                await EnsureUserAsync(
                    userManager,
                    logger,
                    email: DemoCaretakerEmail,
                    fullName: "Ramon Cruz",
                    role: AppRoles.Caretaker,
                    landlordId: landlord.Id,
                    password: caretakerPassword);
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Identity seeding skipped (apply EF Core migrations first with 'dotnet ef database update').");
        }
    }

    private static string? ResolveSeedPassword(string? configuredPassword, string devFallback, IHostEnvironment env)
    {
        if (!string.IsNullOrWhiteSpace(configuredPassword))
            return configuredPassword;

        return env.IsDevelopment() ? devFallback : null;
    }

    private static async Task<ApplicationUser?> EnsureUserAsync(
        UserManager<ApplicationUser> userManager,
        ILogger logger,
        string email,
        string fullName,
        string role,
        string? landlordId,
        string? password)
    {
        var existing = await userManager.FindByEmailAsync(email);
        if (existing is not null)
        {
            if (!await userManager.IsInRoleAsync(existing, role))
                await userManager.AddToRoleAsync(existing, role);

            return existing;
        }

        if (string.IsNullOrWhiteSpace(password))
        {
            logger.LogInformation("Skipping demo account {Email} because no seed password is configured outside Development.", email);
            return null;
        }

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FullName = fullName,
            LandlordId = landlordId,
            IsActive = true
        };

        var createResult = await userManager.CreateAsync(user, password);
        if (!createResult.Succeeded)
        {
            logger.LogWarning("Failed to seed user {Email}: {Errors}",
                email, string.Join(", ", createResult.Errors.Select(e => e.Description)));
            return null;
        }

        await userManager.AddToRoleAsync(user, role);
        logger.LogInformation("Seeded demo {Role} account: {Email}", role, email);
        return user;
    }
}
