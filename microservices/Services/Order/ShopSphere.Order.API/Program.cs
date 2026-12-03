using Microsoft.EntityFrameworkCore;
using Serilog;
using ShopSphere.Ordering;

// =====================================================================
// ORDER SERVICE  (http://localhost:5103)
// Owns: carts, addresses, orders, order history, dashboard + reports.
// Database: ShopSphere_OrderDb
// Publishes: order.placed, order.status-changed, order.cart-abandoned
// Listens to: catalog.stock-*, payment.*        (queue "order-service")
// Calls (HTTP): Catalog (prices, stock), Identity (customer count)
// =====================================================================

Log.Logger = new LoggerConfiguration().WriteTo.Console().CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    builder.Host.UseSerilog((context, loggerConfig) => loggerConfig.ReadFrom.Configuration(context.Configuration));

    // ---------- Database ----------
    string connectionString = builder.Configuration.GetConnectionString("OrderDb")
        ?? throw new Exception("Connection string 'OrderDb' is missing (set it in user-secrets).");
    builder.Services.AddDbContext<OrderDbContext>(options => options.UseSqlServer(connectionString));

    // ---------- HTTP clients to other services ----------
    // AddHttpClient gives each client a ready HttpClient with the base address of the other service.
    builder.Services.AddHttpClient<CatalogClient>(client =>
    {
        client.BaseAddress = new Uri(builder.Configuration["ServiceUrls:Catalog"]!);
        client.Timeout = TimeSpan.FromSeconds(10);
    });
    builder.Services.AddHttpClient<IdentityClient>(client =>
    {
        client.BaseAddress = new Uri(builder.Configuration["ServiceUrls:Identity"]!);
        client.Timeout = TimeSpan.FromSeconds(10);
    });

    // ---------- Our services ----------
    builder.Services.AddScoped<CartService>();
    builder.Services.AddScoped<AddressService>();
    builder.Services.AddScoped<OrderService>();
    builder.Services.AddScoped<ReportService>();

    // ---------- Shared setup (BuildingBlocks) ----------
    builder.Services.AddControllersAndSwagger("ShopSphere Order API");
    builder.Services.AddJwtAuthentication(builder.Configuration);
    builder.Services.AddRabbitMqWithOutbox<OrderDbContext>(builder.Configuration);

    // ---------- Background workers ----------
    builder.Services.AddHostedService<OrderSagaConsumer>();        // RabbitMQ listener
    builder.Services.AddHostedService<ReservationExpiryWorker>();  // every minute (was a Hangfire job)
    builder.Services.AddHostedService<AbandonedCartWorker>();      // every hour  (was a Hangfire job)

    var app = builder.Build();

    using (var scope = app.Services.CreateScope())
    {
        await scope.ServiceProvider.GetRequiredService<OrderDbContext>().Database.MigrateAsync();
    }

    app.UseSerilogRequestLogging();
    app.UseServiceDefaults();

    app.Run();
}
catch (Exception ex) when (ex is not HostAbortedException)
{
    Log.Fatal(ex, "Order service failed to start");
}
finally
{
    Log.CloseAndFlush();
}
