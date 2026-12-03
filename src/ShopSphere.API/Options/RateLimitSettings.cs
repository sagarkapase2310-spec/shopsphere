namespace ShopSphere.API.Options;

// Filled from the "RateLimitSettings" section of appsettings.json.
public class RateLimitSettings
{
    public const string SectionName = "RateLimitSettings";

    // Normal API calls: how many requests ONE IP address can make per minute.
    public int GeneralPermitPerMinute { get; set; } = 600;

    // Login / register / forgot password: much lower, to stop password guessing.
    public int AuthPermitPerMinute { get; set; } = 10;
}
