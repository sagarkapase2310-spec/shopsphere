namespace ShopSphere.Infrastructure.Settings;

// Filled from the "PaymentSettings" section (secret is in user-secrets, not in the repo).
public class PaymentSettings
{
    public const string SectionName = "PaymentSettings";

    // Shared secret between us and the gateway. Used to check the webhook signature.
    public string WebhookSecret { get; set; } = string.Empty;
}
