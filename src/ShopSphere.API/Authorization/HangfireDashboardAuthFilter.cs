using System.IdentityModel.Tokens.Jwt;
using Hangfire.Dashboard;
using ShopSphere.API.Extensions;
using ShopSphere.Domain.Common;
using ShopSphere.Infrastructure.Settings;

namespace ShopSphere.API.Authorization;

// Decides who can open the Hangfire dashboard (/hangfire).
//
// Problem: the browser opens /hangfire as a normal page, so it does NOT send our
// "Authorization: Bearer ..." header (the token lives only in React's memory).
// Solution: the admin panel first calls POST /api/admin/hangfire-access, which puts the
// admin's JWT in a short HttpOnly cookie for the /hangfire path. This filter checks that cookie.
public class HangfireDashboardAuthFilter : IDashboardAuthorizationFilter
{
    public const string CookieName = "hangfire_access";

    private readonly JwtSettings _jwtSettings;

    public HangfireDashboardAuthFilter(JwtSettings jwtSettings)
    {
        _jwtSettings = jwtSettings;
    }

    public bool Authorize(DashboardContext context)
    {
        var httpContext = context.GetHttpContext();

        string? token = httpContext.Request.Cookies[CookieName];
        if (string.IsNullOrEmpty(token))
        {
            return false;
        }

        try
        {
            // Same checks as the API: signature, issuer, audience, not expired.
            var handler = new JwtSecurityTokenHandler { MapInboundClaims = false };
            var user = handler.ValidateToken(token, ServiceExtensions.CreateTokenValidationParameters(_jwtSettings), out _);

            // Only Super Admin and Admin.
            return user.IsInRole(Roles.SuperAdmin) || user.IsInRole(Roles.Admin);
        }
        catch
        {
            return false; // bad or expired token
        }
    }
}
