using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Serilog;
using ShopSphere.Identity;

// =====================================================================
// IDENTITY SERVICE  (http://localhost:5101)
// Owns: users, roles, login, JWT tokens, refresh tokens.
// Database: ShopSphere_IdentityDb
// Publishes: identity.user-registered, identity.password-reset-requested
// Listens to: nothing
// =====================================================================

Log.Logger = new LoggerConfiguration().WriteTo.Console().CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    builder.Host.UseSerilog((context, loggerConfig) => loggerConfig.ReadFrom.Configuration(context.Configuration));

    // ---------- Database ----------
    string connectionString = builder.Configuration.GetConnectionString("IdentityDb")
        ?? throw new Exception("Connection string 'IdentityDb' is missing (set it in user-secrets).");
    builder.Services.AddDbContext<AuthDbContext>(options => options.UseSqlServer(connectionString));

    // ---------- Settings ----------
    builder.Services.Configure<JwtSettings>(builder.Configuration.GetSection(JwtSettings.SectionName));
    builder.Services.Configure<AppUrlSettings>(builder.Configuration.GetSection(AppUrlSettings.SectionName));
    builder.Services.Configure<SeedSettings>(builder.Configuration.GetSection(SeedSettings.SectionName));

    // ---------- ASP.NET Core Identity (same rules as the monolith) ----------
    builder.Services.AddIdentityCore<ApplicationUser>(options =>
        {
            options.Password.RequiredLength = 8;
            options.Password.RequireDigit = true;
            options.Password.RequireUppercase = true;
            options.Password.RequireLowercase = true;
            options.Password.RequireNonAlphanumeric = true;
            options.User.RequireUniqueEmail = true;
        })
        .AddRoles<IdentityRole<int>>()
        .AddEntityFrameworkStores<AuthDbContext>()
        .AddDefaultTokenProviders();

    builder.Services.Configure<DataProtectionTokenProviderOptions>(options => options.TokenLifespan = TimeSpan.FromHours(1));

    // ---------- Our services ----------
    builder.Services.AddScoped<TokenService>();
    builder.Services.AddScoped<AuthService>();
    builder.Services.AddScoped<UserService>();

    // ---------- Shared setup (BuildingBlocks) ----------
    builder.Services.AddControllersAndSwagger("ShopSphere Identity API");
    builder.Services.AddJwtAuthentication(builder.Configuration);
    builder.Services.AddRabbitMqWithOutbox<AuthDbContext>(builder.Configuration);   // outbox -> RabbitMQ

    var app = builder.Build();

    // Create / update the database tables, then add roles and admin users.
    using (var scope = app.Services.CreateScope())
    {
        await scope.ServiceProvider.GetRequiredService<AuthDbContext>().Database.MigrateAsync();
    }
    await DbSeeder.SeedAsync(app.Services);

    app.UseSerilogRequestLogging();
    app.UseServiceDefaults();

    app.Run();
}
catch (Exception ex) when (ex is not HostAbortedException)
{
    Log.Fatal(ex, "Identity service failed to start");
}
finally
{
    Log.CloseAndFlush();
}
