using Serilog;
using ShopSphere.API.Extensions;
using ShopSphere.API.Middleware;
using ShopSphere.Application;
using ShopSphere.Infrastructure;
using ShopSphere.Infrastructure.Persistence;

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

    var app = builder.Build();

    // ---------- Create roles and first admin users (only if missing) ----------
    await DbSeeder.SeedAsync(app.Services);

    // ---------- Request pipeline (order matters) ----------
    app.UseMiddleware<ExceptionMiddleware>();   // 1. catch all errors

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

    app.UseCors(ServiceExtensions.CorsPolicyName);  // 4. allow the React app

    app.UseAuthentication();                    // 5. read the JWT -> who is the user?
    app.UseAuthorization();                     // 6. check roles / policies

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
