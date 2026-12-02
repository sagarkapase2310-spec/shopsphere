namespace ShopSphere.Infrastructure.Settings;

// Filled from the "AppUrlSettings" section of appsettings.json.
public class AppUrlSettings
{
    public const string SectionName = "AppUrlSettings";

    // Address of the React app. Used to build the "reset password" link in emails.
    public string FrontendBaseUrl { get; set; } = string.Empty;
}
