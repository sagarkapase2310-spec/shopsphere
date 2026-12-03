namespace ShopSphere.Infrastructure.Settings;

// Filled from the "EmailSettings" section of appsettings.json.
// If SmtpHost is empty, emails are only written to the log (LogEmailService).
public class EmailSettings
{
    public const string SectionName = "EmailSettings";

    public string SmtpHost { get; set; } = string.Empty;

    public int SmtpPort { get; set; } = 587;

    public string SmtpUser { get; set; } = string.Empty;

    public string SmtpPassword { get; set; } = string.Empty;

    public bool EnableSsl { get; set; } = true;

    public string FromEmail { get; set; } = "no-reply@shopsphere.local";

    // Who gets the low stock alerts.
    public string AdminAlertEmail { get; set; } = "admin@shopsphere.com";

    // FOR TESTING RETRIES: emails to addresses that start with this text fail on purpose.
    // Example: "fail" -> fail@test.com always fails. Empty = turned off.
    public string TestFailPrefix { get; set; } = string.Empty;
}
