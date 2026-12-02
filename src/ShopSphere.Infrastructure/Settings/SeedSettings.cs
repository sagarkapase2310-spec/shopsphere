namespace ShopSphere.Infrastructure.Settings;

// The first Super Admin and Admin accounts, created when the API starts.
// Filled from the "SeedSettings" section (only set in appsettings.Development.json).
public class SeedSettings
{
    public const string SectionName = "SeedSettings";

    public string SuperAdminEmail { get; set; } = string.Empty;

    public string SuperAdminPassword { get; set; } = string.Empty;

    public string AdminEmail { get; set; } = string.Empty;

    public string AdminPassword { get; set; } = string.Empty;
}
