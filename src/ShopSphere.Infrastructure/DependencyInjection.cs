using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ShopSphere.Application.Interfaces;
using ShopSphere.Infrastructure.Identity;
using ShopSphere.Infrastructure.Persistence;
using ShopSphere.Infrastructure.Services;
using ShopSphere.Infrastructure.Settings;

namespace ShopSphere.Infrastructure;

// All services of the Infrastructure layer are registered here.
// Program.cs calls: builder.Services.AddInfrastructure(builder.Configuration);
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        // ---------- Database ----------
        // Read the connection string from appsettings.json -> "ConnectionStrings" -> "SQLServerConn"
        string? connectionString = configuration.GetConnectionString("SQLServerConn");

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new Exception("Connection string 'SQLServerConn' is missing in appsettings.");
        }

        services.AddDbContext<AppDbContext>(options =>
            options.UseSqlServer(connectionString));

        // ---------- Settings (strongly typed options) ----------
        services.Configure<JwtSettings>(configuration.GetSection(JwtSettings.SectionName));
        services.Configure<AppUrlSettings>(configuration.GetSection(AppUrlSettings.SectionName));
        services.Configure<SeedSettings>(configuration.GetSection(SeedSettings.SectionName));

        // ---------- ASP.NET Core Identity (users, roles, password hashing) ----------
        services.AddIdentityCore<ApplicationUser>(options =>
            {
                // Password strength rules
                options.Password.RequiredLength = 8;
                options.Password.RequireDigit = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireNonAlphanumeric = true;

                options.User.RequireUniqueEmail = true;
            })
            .AddRoles<IdentityRole<int>>()
            .AddEntityFrameworkStores<AppDbContext>()
            .AddDefaultTokenProviders();   // needed for "reset password" tokens

        // Reset password link is valid for 1 hour.
        services.Configure<DataProtectionTokenProviderOptions>(options =>
            options.TokenLifespan = TimeSpan.FromHours(1));

        // ---------- Our services ----------
        services.AddScoped<TokenService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<IEmailService, LogEmailService>();

        return services;
    }
}
