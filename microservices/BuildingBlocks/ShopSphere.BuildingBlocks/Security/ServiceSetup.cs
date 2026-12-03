using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

namespace ShopSphere.BuildingBlocks;

// Setup code that is the SAME in every service, so each Program.cs stays short.
public static class ServiceSetup
{
    // ---------------------------------------------------------------------
    // Controllers + Swagger
    // ---------------------------------------------------------------------
    public static IServiceCollection AddControllersAndSwagger(this IServiceCollection services, string serviceName)
    {
        services.AddControllers();
        services.AddEndpointsApiExplorer();

        services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new OpenApiInfo { Title = serviceName, Version = "v1" });

            // "Authorize" button in Swagger: paste a JWT (get it from the Identity service login).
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

        return services;
    }

    // ---------------------------------------------------------------------
    // JWT check
    // ---------------------------------------------------------------------
    // ONLY the Identity service CREATES tokens.
    // Every service CHECKS tokens itself with the same secret key, so it does not need to call Identity.
    // (In a real company you would use a private/public key pair (RS256), so only Identity has the private key.)
    public static IServiceCollection AddJwtAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        var jwtSettings = configuration.GetSection(JwtSettings.SectionName).Get<JwtSettings>() ?? new JwtSettings();

        if (jwtSettings.SecretKey.Length < 32)
        {
            throw new Exception("JwtSettings:SecretKey must be at least 32 characters (set it in user-secrets).");
        }

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                // Keep claim names as they are in the token ("sub", "role"...).
                options.MapInboundClaims = false;

                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwtSettings.Issuer,

                    ValidateAudience = true,
                    ValidAudience = jwtSettings.Audience,

                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.SecretKey)),

                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.Zero,

                    NameClaimType = "name",
                    RoleClaimType = "role"
                };
            });

        services.AddAuthorization(options =>
        {
            options.AddPolicy(Policies.SuperAdminOnly, policy => policy.RequireRole(Roles.SuperAdmin));
            options.AddPolicy(Policies.AdminOnly, policy => policy.RequireRole(Roles.SuperAdmin, Roles.Admin));
            options.AddPolicy(Policies.StaffOnly, policy => policy.RequireRole(Roles.SuperAdmin, Roles.Admin, Roles.SupportAgent));
            options.AddPolicy(Policies.CustomerOnly, policy => policy.RequireRole(Roles.Customer));
        });

        return services;
    }

    // ---------------------------------------------------------------------
    // The request pipeline, the same for every service
    // ---------------------------------------------------------------------
    public static void UseServiceDefaults(this WebApplication app)
    {
        app.UseMiddleware<ExceptionMiddleware>();   // 1. catch all errors

        if (app.Environment.IsDevelopment())
        {
            app.UseSwagger();                       // 2. Swagger of THIS service (for testing one service alone)
            app.UseSwaggerUI();
        }

        app.UseAuthentication();                    // 3. read the JWT
        app.UseAuthorization();                     // 4. check roles / policies

        app.MapControllers();
    }
}
