namespace ShopSphere.API.Options;

// Strongly typed settings class.
// It is filled from the "CorsSettings" section of appsettings.json.
public class CorsSettings
{
    public const string SectionName = "CorsSettings";

    // The website addresses that are allowed to call our API (our React app).
    public string[] AllowedOrigins { get; set; } = Array.Empty<string>();
}
