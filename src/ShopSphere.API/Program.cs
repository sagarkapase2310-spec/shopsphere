using Hangfire;
using Serilog;
using ShopSphere.API.Authorization;
using ShopSphere.API.Extensions;
using ShopSphere.API.Middleware;
using ShopSphere.Application;
using ShopSphere.Infrastructure;
using ShopSphere.Infrastructure.BackgroundJobs;
using ShopSphere.Infrastructure.Persistence;
using ShopSphere.Infrastructure.Settings;

// Start a simple logger first, so we can log errors that happen during startup.
Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .CreateBootstrapLogger();

try
{
    Log.Information("Starting ShopSphere API");

    var builder = WebApplication.CreateBuilder(args);

    // ---------- Serilog (settings come from the "Serilog" section of appsettings.json) ----------
    builder.Host.UseSerilog((context, loggerConfig) =>
        loggerConfig.ReadFrom.Configuration(context.Configuration));

    // ---------- Register services (one method per layer) ----------
    builder.Services.AddApplication();
    builder.Services.AddInfrastructure(builder.Configuration);
    builder.Services.AddApiServices(builder.Configuration);
    builder.Services.AddJwtAuthentication(builder.Configuration);
    builder.Services.AddPerformanceServices(builder.Configuration);   // compression + rate limiting

    var app = builder.Build();

    // ---------- Create roles and first admin users (only if missing) ----------
    await DbSeeder.SeedAsync(app.Services);

    // ---------- Request pipeline (order matters) ----------
    app.UseMiddleware<ExceptionMiddleware>();   // 1. catch all errors

    app.UseResponseCompression();               // zip big responses (must be early, before anything writes the body)

    app.UseSerilogRequestLogging();             // 2. log every request

    if (app.Environment.IsDevelopment())
    {
        app.UseSwagger();                       // 3. Swagger only on the developer machine
        app.UseSwaggerUI();
    }
    else
    {
        app.UseHttpsRedirection();
    }

    app.UseStaticFiles();                       // serve files from wwwroot (product images)

    app.UseCors(ServiceExtensions.CorsPolicyName);  // 4. allow the React app

    app.UseRateLimiter();                       // too many requests from one IP -> 429

    app.UseAuthentication();                    // 5. read the JWT -> who is the user?
    app.UseAuthorization();                     // 6. check roles / policies

    // ---------- Hangfire dashboard: /hangfire (admins only, see HangfireDashboardAuthFilter) ----------
    var jwtSettings = builder.Configuration.GetSection(JwtSettings.SectionName).Get<JwtSettings>()!;
    app.UseHangfireDashboard("/hangfire", new DashboardOptions
    {
        DashboardTitle = "ShopSphere jobs",
        Authorization = new[] { new HangfireDashboardAuthFilter(jwtSettings) }
    });

    // ---------- Recurring jobs (Hangfire runs them on a timetable) ----------
    var recurringJobs = app.Services.GetRequiredService<IRecurringJobManager>();
    recurringJobs.AddOrUpdate<ReservationExpiryJob>("cancel-expired-orders", job => job.RunAsync(), Cron.Minutely());
    recurringJobs.AddOrUpdate<AbandonedCartJob>("abandoned-cart-reminders", job => job.RunAsync(), Cron.Hourly());

    app.MapControllers();

    app.Run();
}
catch (Exception ex) when (ex is not HostAbortedException)
{
    // HostAbortedException is skipped: "dotnet ef" stops the app on purpose, that is not a real error.
    Log.Fatal(ex, "ShopSphere API failed to start");
}
finally
{
    Log.CloseAndFlush();
}

// Makes the Program class visible to the test project (WebApplicationFactory<Program> needs it).
public partial class Program
{
}
