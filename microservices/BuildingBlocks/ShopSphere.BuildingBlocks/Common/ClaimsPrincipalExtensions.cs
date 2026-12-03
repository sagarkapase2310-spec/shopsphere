using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace ShopSphere.BuildingBlocks;

// Small helpers to read the logged-in user from the JWT.
// Every service can read the token itself, so no service needs to ask Identity "who is this user?".
public static class ClaimsPrincipalExtensions
{
    // Reads the logged-in user's id from the "sub" claim of the JWT.
    // Usage in a controller: int userId = User.GetUserId();
    public static int GetUserId(this ClaimsPrincipal user)
    {
        string? value = user.FindFirstValue(JwtRegisteredClaimNames.Sub);

        if (!int.TryParse(value, out int userId))
        {
            throw new UnauthorizedAccessException("User id is missing in the token.");
        }

        return userId;
    }

    public static string GetEmail(this ClaimsPrincipal user)
    {
        return user.FindFirstValue(JwtRegisteredClaimNames.Email) ?? string.Empty;
    }

    // "name" claim = "FirstName LastName"
    public static string GetFullName(this ClaimsPrincipal user)
    {
        return user.FindFirstValue(JwtRegisteredClaimNames.Name) ?? string.Empty;
    }

    // Super Admin, Admin or Support Agent
    public static bool IsStaff(this ClaimsPrincipal user)
    {
        return user.IsInRole(Roles.SuperAdmin) || user.IsInRole(Roles.Admin) || user.IsInRole(Roles.SupportAgent);
    }

    public static bool IsAdmin(this ClaimsPrincipal user)
    {
        return user.IsInRole(Roles.SuperAdmin) || user.IsInRole(Roles.Admin);
    }
}
