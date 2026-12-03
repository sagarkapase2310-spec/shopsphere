using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Serilog;
using ShopSphere.Catalog;

// =====================================================================
// CATALOG SERVICE  (http://localhost:5102)
// Owns: categories, products, product images, stock + stock history.
// Database: ShopSphere_CatalogDb
// Publishes: catalog.stock-reserved, catalog.stock-reservation-failed, catalog.low-stock
// Listens to: order.placed, order.status-changed      (queue "catalog-service")
// =====================================================================

Log.Logger = new LoggerConfiguration().WriteTo.Console().CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    builder.Host.UseSerilog((context, loggerConfig) => loggerConfig.ReadFrom.Configuration(context.Configuration));

    // ---------- Database ----------
    string connectionString = builder.Configuration.GetConnectionString("CatalogDb")
        ?? throw new Exception("Connection string 'CatalogDb' is missing (set it in user-secrets).");
    builder.Services.AddDbContext<CatalogDbContext>(options => options.UseSqlServer(connectionString));

    // ---------- Cache (Redis if set, otherwise memory - same as the monolith) ----------
    string? redisConnection = builder.Configuration.GetConnectionString("Redis");
    if (!string.IsNullOrWhiteSpace(redisConnection))
    {
        builder.Services.AddStackExchangeRedisCache(options =>
        {
            options.Configuration = redisConnection;
            options.InstanceName = "ShopSphere:Catalog:";
        });
    }
    else
    {
        builder.Services.AddDistributedMemoryCache();
    }

    // ---------- Our services ----------
    builder.Services.AddScoped<CategoryService>();
    builder.Services.AddScoped<ProductService>();
    builder.Services.AddScoped<InventoryService>();
    builder.Services.AddScoped<IFileStorageService, LocalFileStorageService>();
    builder.Services.AddValidatorsFromAssemblyContaining<ProductRequestValidator>();

    // ---------- Shared setup (BuildingBlocks) ----------
    builder.Services.AddControllersAndSwagger("ShopSphere Catalog API");
    builder.Services.AddJwtAuthentication(builder.Configuration);
    builder.Services.AddRabbitMqWithOutbox<CatalogDbContext>(builder.Configuration);

    // ---------- RabbitMQ listener (a background worker) ----------
    builder.Services.AddHostedService<OrderEventsConsumer>();

    var app = builder.Build();

    using (var scope = app.Services.CreateScope())
    {
        var dbContext = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
        await dbContext.Database.MigrateAsync();

        if (app.Environment.IsDevelopment())
        {
            await DbSeeder.SeedSampleCatalogAsync(dbContext, app.Logger);
        }
    }

    app.UseSerilogRequestLogging();
    app.UseStaticFiles();   // product images: wwwroot/uploads/...
    app.UseServiceDefaults();

    app.Run();
}
catch (Exception ex) when (ex is not HostAbortedException)
{
    Log.Fatal(ex, "Catalog service failed to start");
}
finally
{
    Log.CloseAndFlush();
}
