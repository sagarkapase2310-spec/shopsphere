using System.IO.Compression;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.ResponseCompression;
using Serilog;

// =====================================================================
// API GATEWAY  (http://localhost:5000)
//
// The React app talks ONLY to this address. The gateway looks at the URL and
// forwards the request to the right service ("reverse proxy"):
//
//   /api/auth/...              -> Identity      (5101)
//   /api/products/...          -> Catalog       (5102)
//   /api/orders/...            -> Order         (5103)
//   /api/payments/...          -> Payment       (5104)
//   /api/admin/notifications   -> Notification  (5105)
//   (the full list is in appsettings.json -> "ReverseProxy")
//
// Things done ONCE here instead of in every service: CORS, rate limiting, compression.
// =====================================================================

Log.Logger = new LoggerConfiguration().WriteTo.Console().CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    builder.Host.UseSerilog((context, loggerConfig) => loggerConfig.ReadFrom.Configuration(context.Configuration));

    // ---------- YARP: routes and clusters come from appsettings.json ----------
    builder.Services.AddReverseProxy()
        .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"));

    // ---------- CORS: allow the React app (only the gateway needs this now) ----------
    string[] allowedOrigins = builder.Configuration.GetSection("CorsSettings:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>();
    builder.Services.AddCors(options =>
    {
        options.AddPolicy("ReactAppPolicy", policy =>
        {
            policy.WithOrigins(allowedOrigins)
                  .AllowAnyHeader()
                  .AllowAnyMethod()
                  .AllowCredentials();   // the browser must send the refresh token cookie
        });
    });

    // ---------- Response compression (same as the monolith, Phase 9) ----------
    builder.Services.AddResponseCompression(options =>
    {
        options.EnableForHttps = true;
        options.Providers.Add<BrotliCompressionProvider>();
        options.Providers.Add<GzipCompressionProvider>();
    });
    builder.Services.Configure<BrotliCompressionProviderOptions>(o => o.Level = CompressionLevel.Fastest);
    builder.Services.Configure<GzipCompressionProviderOptions>(o => o.Level = CompressionLevel.Fastest);

    // ---------- Rate limiting (same numbers as the monolith) ----------
    int generalPerMinute = builder.Configuration.GetValue("RateLimitSettings:GeneralPermitPerMinute", 600);
    int authPerMinute = builder.Configuration.GetValue("RateLimitSettings:AuthPermitPerMinute", 10);

    builder.Services.AddRateLimiter(options =>
    {
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        options.OnRejected = async (context, cancellationToken) =>
        {
            context.HttpContext.Response.Headers.RetryAfter = "60";
            await context.HttpContext.Response.WriteAsJsonAsync(
                new { message = "Too many requests. Please wait a minute and try again." }, cancellationToken);
        };

        // 1. Every request: N per minute per IP. The payment webhook is not limited (it is checked by its signature).
        options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
        {
            if (httpContext.Request.Path.StartsWithSegments("/api/payments/webhook"))
            {
                return RateLimitPartition.GetNoLimiter("webhook");
            }

            return RateLimitPartition.GetFixedWindowLimiter(
                partitionKey: GetClientIp(httpContext),
                factory: _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = generalPerMinute,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0
                });
        });

        // 2. Strict policy "auth": used by the login/register/forgot/reset route in appsettings.json ("RateLimiterPolicy": "auth").
        options.AddPolicy("auth", httpContext =>
            RateLimitPartition.GetFixedWindowLimiter(
                partitionKey: GetClientIp(httpContext),
                factory: _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = authPerMinute,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0
                }));
    });

    // Used by /api/health to call every service.
    builder.Services.AddHttpClient();

    var app = builder.Build();

    app.UseResponseCompression();
    app.UseSerilogRequestLogging();
    app.UseCors("ReactAppPolicy");
    app.UseRateLimiter();

    // GET /api/health  -> asks every service "are you OK?" and returns one answer.
    app.MapGet("/api/health", async (IHttpClientFactory httpClientFactory, IConfiguration configuration, IWebHostEnvironment environment) =>
    {
        var services = new List<object>();
        bool allOk = true;

        // The service addresses are the "clusters" of YARP in appsettings.json.
        foreach (var cluster in configuration.GetSection("ReverseProxy:Clusters").GetChildren())
        {
            string address = cluster["Destinations:main:Address"] ?? string.Empty;
            string status;

            try
            {
                var client = httpClientFactory.CreateClient();
                client.Timeout = TimeSpan.FromSeconds(3);
                var response = await client.GetAsync(address.TrimEnd('/') + "/api/health");
                status = response.IsSuccessStatusCode ? "OK" : $"Error {(int)response.StatusCode}";
            }
            catch
            {
                status = "Not running";
            }

            if (status != "OK")
            {
                allOk = false;
            }

            services.Add(new { name = cluster.Key, address, status });
        }

        // Same first 4 fields as the monolith, so the React dashboard still works.
        return Results.Ok(new
        {
            status = allOk ? "Gateway is running, all services OK" : "Gateway is running, some services are DOWN",
            database = allOk ? "Connected (every service has its own database)" : "See services list",
            environment = environment.EnvironmentName,
            serverTimeUtc = DateTime.UtcNow,
            services
        });
    });

    // Everything else -> YARP forwards it to a service.
    app.MapReverseProxy();

    app.Run();
}
catch (Exception ex) when (ex is not HostAbortedException)
{
    Log.Fatal(ex, "Gateway failed to start");
}
finally
{
    Log.CloseAndFlush();
}

static string GetClientIp(HttpContext httpContext)
{
    return httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
}
