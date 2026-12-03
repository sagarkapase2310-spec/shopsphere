using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using ShopSphere.API.Authorization;
using ShopSphere.API.Options;
using ShopSphere.Domain.Common;
using ShopSphere.Infrastructure.Settings;

namespace ShopSphere.API.Extensions;

// Setup code for the API layer, kept here so Program.cs stays short.
public static class ServiceExtensions
{
    public const string CorsPolicyName = "ReactAppPolicy";

    public static IServiceCollection AddApiServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddControllers();

        // ---------- Swagger ----------
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "ShopSphere API",
                Version = "v1",
                Description = "E-commerce order management API"
            });

            // Adds the "Authorize" button in Swagger, so you can paste a JWT and call protected APIs.
            options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
            {
                Name = "Authorization",
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                In = ParameterLocation.Header,
                Description = "Paste the access token here (without the word Bearer)."
            });

            options.AddSecurityRequirement(new OpenApiSecurityRequirement
            {
                {
                    new OpenApiSecurityScheme
                    {
                        Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
                    },
                    Array.Empty<string>()
                }
            });
        });

        // ---------- Strongly typed settings ----------
        services.Configure<CorsSettings>(configuration.GetSection(CorsSettings.SectionName));

        // ---------- CORS (allow our React app to call the API) ----------
        var corsSettings = configuration.GetSection(CorsSettings.SectionName).Get<CorsSettings>() ?? new CorsSettings();

        services.AddCors(options =>
        {
            options.AddPolicy(CorsPolicyName, policy =>
            {
                policy.WithOrigins(corsSettings.AllowedOrigins)
                      .AllowAnyHeader()
                      .AllowAnyMethod()
                      .AllowCredentials();   // needed so the browser sends the refresh token cookie
            });
        });

        return services;
    }

    // The rules to check a JWT. Used by the API and by the Hangfire dashboard login check.
    public static TokenValidationParameters CreateTokenValidationParameters(JwtSettings jwtSettings)
    {
        return new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtSettings.Issuer,

            ValidateAudience = true,
            ValidAudience = jwtSettings.Audience,

            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.SecretKey)),

            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero,   // token expires exactly on time

            NameClaimType = "name",
            RoleClaimType = "role"       // so [Authorize(Roles = ...)] and policies read our "role" claim
        };
    }

    public static IServiceCollection AddJwtAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        var jwtSettings = configuration.GetSection(JwtSettings.SectionName).Get<JwtSettings>() ?? new JwtSettings();

        if (jwtSettings.SecretKey.Length < 32)
        {
            throw new Exception("JwtSettings:SecretKey must be at least 32 characters.");
        }

        // ---------- Authentication: "who are you?" (check the JWT) ----------
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                // Keep claim names as they are in the token ("sub", "role"...).
                options.MapInboundClaims = false;

                options.TokenValidationParameters = CreateTokenValidationParameters(jwtSettings);
            });

        // ---------- Authorization: "what are you allowed to do?" ----------
        services.AddAuthorization(options =>
        {
            options.AddPolicy(Policies.SuperAdminOnly, policy =>
                policy.RequireRole(Roles.SuperAdmin));

            options.AddPolicy(Policies.AdminOnly, policy =>
                policy.RequireRole(Roles.SuperAdmin, Roles.Admin));

            options.AddPolicy(Policies.StaffOnly, policy =>
                policy.RequireRole(Roles.SuperAdmin, Roles.Admin, Roles.SupportAgent));

            options.AddPolicy(Policies.CustomerOnly, policy =>
                policy.RequireRole(Roles.Customer));
        });

        return services;
    }
}
