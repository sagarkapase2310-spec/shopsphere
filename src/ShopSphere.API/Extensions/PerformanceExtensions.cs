using System.IO.Compression;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.ResponseCompression;
using ShopSphere.API.Options;

namespace ShopSphere.API.Extensions;

// Phase 9: response compression + rate limiting.
public static class PerformanceExtensions
{
    // Name of the strict policy used on login / register / forgot password.
    public const string AuthRateLimitPolicy = "auth";

    public static IServiceCollection AddPerformanceServices(this IServiceCollection services, IConfiguration configuration)
    {
        // ---------- Response compression ----------
        // Big JSON answers (product lists, reports) are zipped before sending.
        // The browser unzips them automatically. Less data = faster on slow networks.
        services.AddResponseCompression(options =>
        {
            options.EnableForHttps = true;
            options.Providers.Add<BrotliCompressionProvider>();
            options.Providers.Add<GzipCompressionProvider>();
        });
        services.Configure<BrotliCompressionProviderOptions>(o => o.Level = CompressionLevel.Fastest);
        services.Configure<GzipCompressionProviderOptions>(o => o.Level = CompressionLevel.Fastest);

        // ---------- Rate limiting ----------
        var settings = configuration.GetSection(RateLimitSettings.SectionName).Get<RateLimitSettings>() ?? new RateLimitSettings();

        services.AddRateLimiter(options =>
        {
            // When a client is over the limit: answer 429 "Too Many Requests".
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = async (context, cancellationToken) =>
            {
                context.HttpContext.Response.Headers.RetryAfter = "60";
                await context.HttpContext.Response.WriteAsJsonAsync(
                    new { message = "Too many requests. Please wait a minute and try again." }, cancellationToken);
            };

            // 1. General limit for EVERY request: N requests per minute per IP address ("fixed window").
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: GetClientIp(httpContext),
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = settings.GeneralPermitPerMinute,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0
                    }));

            // 2. Strict limit, only where we put [EnableRateLimiting("auth")]: login, register, forgot password.
            options.AddPolicy(AuthRateLimitPolicy, httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: GetClientIp(httpContext),
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = settings.AuthPermitPerMinute,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0
                    }));
        });

        return services;
    }

    // Each IP address has its own counter.
    private static string GetClientIp(HttpContext httpContext)
    {
        return httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    }
}
