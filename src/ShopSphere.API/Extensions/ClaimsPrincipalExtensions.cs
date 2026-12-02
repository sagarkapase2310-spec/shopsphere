using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace ShopSphere.API.Extensions;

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
}
