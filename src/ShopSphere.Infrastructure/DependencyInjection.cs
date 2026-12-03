using Hangfire;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ShopSphere.Application.Interfaces;
using ShopSphere.Infrastructure.BackgroundJobs;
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

        // ---------- Cache ----------
        // If a Redis connection string is set -> use Redis.
        // If not -> use the server memory (works with no setup, good for now).
        // Our code only uses IDistributedCache, so it works the same with both.
        string? redisConnection = configuration.GetConnectionString("Redis");
        if (!string.IsNullOrWhiteSpace(redisConnection))
        {
            services.AddStackExchangeRedisCache(options =>
            {
                options.Configuration = redisConnection;
                options.InstanceName = "ShopSphere:";
            });
        }
        else
        {
            services.AddDistributedMemoryCache();
        }

        // ---------- Our services ----------
        services.AddScoped<TokenService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<ICategoryService, CategoryService>();
        services.AddScoped<IProductService, ProductService>();
        services.AddScoped<IFileStorageService, LocalFileStorageService>();
        services.AddScoped<ICartService, CartService>();
        services.AddScoped<IAddressService, AddressService>();
        services.AddScoped<IOrderService, OrderService>();

        // ---------- Payments ----------
        services.Configure<PaymentSettings>(configuration.GetSection(PaymentSettings.SectionName));

        // The test gateway keeps its data in memory, so it must be ONE object for the whole app (singleton).
        services.AddSingleton<TestPaymentGateway>();

        // Which gateway do we use? Now: the test gateway.
        // Later for Razorpay: services.AddScoped<IPaymentGateway, RazorpayGateway>();
        services.AddSingleton<IPaymentGateway>(sp => sp.GetRequiredService<TestPaymentGateway>());

        services.AddScoped<IPaymentService, PaymentService>();

        // ---------- Inventory ----------
        services.AddScoped<IInventoryService, InventoryService>();

        // ---------- Emails + notifications ----------
        services.Configure<EmailSettings>(configuration.GetSection(EmailSettings.SectionName));

        // SMTP host set -> send real emails. Not set -> only write emails to the log.
        string? smtpHost = configuration.GetSection(EmailSettings.SectionName)["SmtpHost"];
        if (!string.IsNullOrWhiteSpace(smtpHost))
        {
            services.AddScoped<IEmailService, SmtpEmailService>();
        }
        else
        {
            services.AddScoped<IEmailService, LogEmailService>();
        }

        services.AddScoped<INotificationService, NotificationService>();

        // ---------- Reports ----------
        services.AddScoped<IReportService, ReportService>();

        // ---------- Hangfire (background jobs, saved in SQL Server) ----------
        // Hangfire creates its own tables (schema "HangFire") in our database the first time.
        services.AddHangfire(config => config
            .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
            .UseSimpleAssemblyNameTypeSerializer()
            .UseRecommendedSerializerSettings()
            .UseSqlServerStorage(connectionString));

        // The Hangfire "server" = worker threads inside our API that run the jobs.
        services.AddHangfireServer();

        // Job classes (Hangfire creates them with dependency injection).
        services.AddScoped<NotificationJob>();
        services.AddScoped<ReservationExpiryJob>();
        services.AddScoped<AbandonedCartJob>();

        return services;
    }
}
