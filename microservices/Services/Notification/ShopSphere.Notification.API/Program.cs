using Microsoft.EntityFrameworkCore;
using Serilog;
using ShopSphere.Notifications;

// =====================================================================
// NOTIFICATION SERVICE  (http://localhost:5105)
// Owns: emails (Notifications table).
// Database: ShopSphere_NotificationDb
// Publishes: nothing
// Listens to: identity.*, order.status-changed, order.cart-abandoned, catalog.low-stock   (queue "notification-service")
// =====================================================================

Log.Logger = new LoggerConfiguration().WriteTo.Console().CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    builder.Host.UseSerilog((context, loggerConfig) => loggerConfig.ReadFrom.Configuration(context.Configuration));

    // ---------- Database ----------
    string connectionString = builder.Configuration.GetConnectionString("NotificationDb")
        ?? throw new Exception("Connection string 'NotificationDb' is missing (set it in user-secrets).");
    builder.Services.AddDbContext<NotificationDbContext>(options => options.UseSqlServer(connectionString));

    // ---------- Settings ----------
    builder.Services.Configure<EmailSettings>(builder.Configuration.GetSection(EmailSettings.SectionName));
    builder.Services.Configure<AppUrlSettings>(builder.Configuration.GetSection(AppUrlSettings.SectionName));

    // SMTP host set -> send real emails. Not set -> only write emails to the log (same as the monolith).
    string? smtpHost = builder.Configuration.GetSection(EmailSettings.SectionName)["SmtpHost"];
    if (!string.IsNullOrWhiteSpace(smtpHost))
    {
        builder.Services.AddScoped<IEmailService, SmtpEmailService>();
    }
    else
    {
        builder.Services.AddScoped<IEmailService, LogEmailService>();
    }

    builder.Services.AddScoped<NotificationService>();

    // ---------- Shared setup (BuildingBlocks) ----------
    builder.Services.AddControllersAndSwagger("ShopSphere Notification API");
    builder.Services.AddJwtAuthentication(builder.Configuration);
    builder.Services.AddRabbitMq(builder.Configuration);              // only listens, so no outbox
    builder.Services.AddHostedService<NotificationConsumer>();

    var app = builder.Build();

    using (var scope = app.Services.CreateScope())
    {
        await scope.ServiceProvider.GetRequiredService<NotificationDbContext>().Database.MigrateAsync();
    }

    app.UseSerilogRequestLogging();
    app.UseServiceDefaults();

    app.Run();
}
catch (Exception ex) when (ex is not HostAbortedException)
{
    Log.Fatal(ex, "Notification service failed to start");
}
finally
{
    Log.CloseAndFlush();
}
