using Microsoft.EntityFrameworkCore;
using Serilog;
using ShopSphere.Payments;

// =====================================================================
// PAYMENT SERVICE  (http://localhost:5104)
// Owns: payments, payment gateway webhooks, refunds.
// Database: ShopSphere_PaymentDb
// Publishes: payment.cod-selected, payment.succeeded, payment.failed, payment.refunded
// Listens to: order.status-changed      (queue "payment-service")
// Calls (HTTP): Order (owner, status and total of an order)
// =====================================================================

Log.Logger = new LoggerConfiguration().WriteTo.Console().CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    builder.Host.UseSerilog((context, loggerConfig) => loggerConfig.ReadFrom.Configuration(context.Configuration));

    // ---------- Database ----------
    string connectionString = builder.Configuration.GetConnectionString("PaymentDb")
        ?? throw new Exception("Connection string 'PaymentDb' is missing (set it in user-secrets).");
    builder.Services.AddDbContext<PaymentDbContext>(options => options.UseSqlServer(connectionString));

    // ---------- HTTP client to the Order service ----------
    builder.Services.AddHttpClient<OrderClient>(client =>
    {
        client.BaseAddress = new Uri(builder.Configuration["ServiceUrls:Order"]!);
        client.Timeout = TimeSpan.FromSeconds(10);
    });

    // ---------- Payment gateway ----------
    builder.Services.Configure<PaymentSettings>(builder.Configuration.GetSection(PaymentSettings.SectionName));

    // The test gateway keeps its data in memory, so it must be ONE object for the whole service (singleton).
    builder.Services.AddSingleton<TestPaymentGateway>();
    // Later for Razorpay: builder.Services.AddScoped<IPaymentGateway, RazorpayGateway>();
    builder.Services.AddSingleton<IPaymentGateway>(sp => sp.GetRequiredService<TestPaymentGateway>());

    builder.Services.AddScoped<PaymentService>();

    // ---------- Shared setup (BuildingBlocks) ----------
    builder.Services.AddControllersAndSwagger("ShopSphere Payment API");
    builder.Services.AddJwtAuthentication(builder.Configuration);
    builder.Services.AddRabbitMqWithOutbox<PaymentDbContext>(builder.Configuration);
    builder.Services.AddHostedService<OrderEventsConsumer>();

    var app = builder.Build();

    using (var scope = app.Services.CreateScope())
    {
        await scope.ServiceProvider.GetRequiredService<PaymentDbContext>().Database.MigrateAsync();
    }

    app.UseSerilogRequestLogging();
    app.UseServiceDefaults();

    app.Run();
}
catch (Exception ex) when (ex is not HostAbortedException)
{
    Log.Fatal(ex, "Payment service failed to start");
}
finally
{
    Log.CloseAndFlush();
}
