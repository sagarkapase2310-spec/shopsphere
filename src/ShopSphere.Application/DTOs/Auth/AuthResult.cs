using ShopSphere.Application.DTOs.Users;

namespace ShopSphere.Application.DTOs.Auth;

// What the AuthService gives back after login / register / refresh.
// The controller puts RefreshToken in an HttpOnly cookie (NOT in the JSON body).
public class AuthResult
{
    public string AccessToken { get; set; } = string.Empty;

    public DateTime AccessTokenExpiresAt { get; set; }

    public string RefreshToken { get; set; } = string.Empty;

    public DateTime RefreshTokenExpiresAt { get; set; }

    public UserProfileDto User { get; set; } = new();
}

// What the React app receives in the JSON body.
public class AuthResponse
{
    public string AccessToken { get; set; } = string.Empty;

    public DateTime AccessTokenExpiresAt { get; set; }

    public UserProfileDto User { get; set; } = new();
}
