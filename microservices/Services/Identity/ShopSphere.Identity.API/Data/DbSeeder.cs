using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ShopSphere.Identity;

// Runs once when the Identity service starts.
// Creates the 4 roles and the first Super Admin / Admin users if they do not exist yet.
// (Sample products are now created by the Catalog service.)
public static class DbSeeder
{
    public static async Task SeedAsync(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();

        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<int>>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var seedSettings = scope.ServiceProvider.GetRequiredService<IOptions<SeedSettings>>().Value;
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<AuthDbContext>>();

        // 1. Roles
        foreach (var roleName in Roles.All)
        {
            if (!await roleManager.RoleExistsAsync(roleName))
            {
                await roleManager.CreateAsync(new IdentityRole<int>(roleName));
                logger.LogInformation("Role created: {Role}", roleName);
            }
        }

        // 2. Users
        await CreateUserAsync(userManager, logger, seedSettings.SuperAdminEmail, seedSettings.SuperAdminPassword, "Super", "Admin", Roles.SuperAdmin);
        await CreateUserAsync(userManager, logger, seedSettings.AdminEmail, seedSettings.AdminPassword, "Shop", "Admin", Roles.Admin);
    }

    private static async Task CreateUserAsync(
        UserManager<ApplicationUser> userManager,
        ILogger logger,
        string email,
        string password,
        string firstName,
        string lastName,
        string role)
    {
        // No email/password in settings -> skip (for example in Production).
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            return;
        }

        if (await userManager.FindByEmailAsync(email) != null)
        {
            return; // already exists
        }

        var user = new ApplicationUser
        {
            Email = email,
            UserName = email,
            FirstName = firstName,
            LastName = lastName,
            EmailConfirmed = true
        };

        var result = await userManager.CreateAsync(user, password);
        if (!result.Succeeded)
        {
            logger.LogError("Could not create seed user {Email}: {Errors}", email,
                string.Join(", ", result.Errors.Select(e => e.Description)));
            return;
        }

        await userManager.AddToRoleAsync(user, role);
        logger.LogInformation("Seed user created: {Email} ({Role})", email, role);
    }
}
