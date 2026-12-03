using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using ShopSphere.Domain.Entities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ShopSphere.Domain.Common;
using ShopSphere.Infrastructure.Identity;
using ShopSphere.Infrastructure.Settings;

namespace ShopSphere.Infrastructure.Persistence;

// Runs once when the API starts.
// Creates the 4 roles and the first Super Admin / Admin users if they do not exist yet.
public static class DbSeeder
{
    public static async Task SeedAsync(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();

        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<int>>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var seedSettings = scope.ServiceProvider.GetRequiredService<IOptions<SeedSettings>>().Value;
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<AppDbContext>>();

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

        // 3. Sample categories and products (only on the developer machine, only if the table is empty)
        var environment = scope.ServiceProvider.GetRequiredService<IHostEnvironment>();
        if (environment.IsDevelopment())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await SeedSampleCatalogAsync(dbContext, logger);
        }
    }

    private static async Task SeedSampleCatalogAsync(AppDbContext dbContext, ILogger logger)
    {
        if (await dbContext.Categories.AnyAsync())
        {
            return; // already has data
        }

        var electronics = new Category { Name = "Electronics", Description = "Phones, laptops and more" };
        var mobiles = new Category { Name = "Mobiles", ParentCategory = electronics };
        var laptops = new Category { Name = "Laptops", ParentCategory = electronics };
        var fashion = new Category { Name = "Fashion", Description = "Clothes and shoes" };
        var shoes = new Category { Name = "Shoes", ParentCategory = fashion };
        var home = new Category { Name = "Home & Kitchen" };

        dbContext.Categories.AddRange(electronics, mobiles, laptops, fashion, shoes, home);

        dbContext.Products.AddRange(
            new Product { Name = "Galaxy A55 5G", Sku = "MOB-SAM-A55", StockQuantity = 25, Price = 32999, Category = mobiles, Description = "6.6 inch display, 128 GB storage." },
            new Product { Name = "Redmi Note 14", Sku = "MOB-XIA-N14", StockQuantity = 40, Price = 17999, Category = mobiles, Description = "Big battery and fast charging." },
            new Product { Name = "iPhone 16", Sku = "MOB-APL-16", StockQuantity = 10, Price = 79900, Category = mobiles, Description = "128 GB, black." },
            new Product { Name = "ThinkPad E14", Sku = "LAP-LEN-E14", StockQuantity = 8, Price = 65990, Category = laptops, Description = "14 inch business laptop, 16 GB RAM." },
            new Product { Name = "MacBook Air M3", Sku = "LAP-APL-M3", StockQuantity = 5, Price = 114900, Category = laptops, Description = "13 inch, 8 GB RAM, 256 GB SSD." },
            new Product { Name = "Running Shoes", Sku = "SHO-RUN-001", StockQuantity = 30, Price = 2499, Category = shoes, Description = "Light running shoes." },
            new Product { Name = "Cotton T-Shirt", Sku = "FAS-TSH-001", StockQuantity = 100, Price = 599, Category = fashion, Description = "100% cotton, regular fit." },
            new Product { Name = "Non-stick Pan", Sku = "HOM-PAN-001", StockQuantity = 0, Price = 1299, Category = home, Description = "24 cm non-stick frying pan." },
            new Product { Name = "Old Model Phone", Sku = "MOB-OLD-001", StockQuantity = 3, Price = 4999, Category = mobiles, IsActive = false, Description = "Inactive product: customers should NOT see this." });

        await dbContext.SaveChangesAsync();

        // Stock history: the first stock of every sample product.
        foreach (var product in dbContext.Products.Local.Where(p => p.StockQuantity > 0))
        {
            dbContext.InventoryTransactions.Add(new InventoryTransaction
            {
                ProductId = product.Id,
                Type = ShopSphere.Domain.Enums.InventoryTransactionType.InitialStock,
                QuantityChange = product.StockQuantity,
                StockAfter = product.StockQuantity,
                Note = "Sample data"
            });
        }

        await dbContext.SaveChangesAsync();
        logger.LogInformation("Sample categories and products created.");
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
