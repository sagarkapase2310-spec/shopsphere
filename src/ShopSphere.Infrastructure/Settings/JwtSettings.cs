namespace ShopSphere.Infrastructure.Settings;

// Filled from the "JwtSettings" section of appsettings.json.
public class JwtSettings
{
    public const string SectionName = "JwtSettings";

    // Who created the token (our API).
    public string Issuer { get; set; } = string.Empty;

    // Who the token is for (our React app).
    public string Audience { get; set; } = string.Empty;

    // Secret key used to sign the token. Must be at least 32 characters.
    public string SecretKey { get; set; } = string.Empty;

    public int AccessTokenMinutes { get; set; } = 15;

    public int RefreshTokenDays { get; set; } = 7;
}
