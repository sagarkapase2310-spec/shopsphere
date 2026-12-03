using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ShopSphere.Application.Interfaces;
using ShopSphere.Infrastructure.Settings;

namespace ShopSphere.Infrastructure.Services;

// A fake email sender: it writes the email to the log instead of sending it.
// Look in the console or the Logs folder to find the email (for example the reset password link).
public class LogEmailService : IEmailService
{
    private readonly ILogger<LogEmailService> _logger;
    private readonly EmailSettings _settings;

    public LogEmailService(ILogger<LogEmailService> logger, IOptions<EmailSettings> settings)
    {
        _logger = logger;
        _settings = settings.Value;
    }

    public Task SendAsync(string toEmail, string subject, string body)
    {
        // Test helper: make some emails fail on purpose, to see Hangfire retries.
        if (!string.IsNullOrEmpty(_settings.TestFailPrefix)
            && toEmail.StartsWith(_settings.TestFailPrefix, StringComparison.OrdinalIgnoreCase))
        {
            throw new Exception($"Test failure: emails to '{toEmail}' always fail (EmailSettings:TestFailPrefix).");
        }

        _logger.LogInformation("EMAIL to {ToEmail} | Subject: {Subject} | Body: {Body}", toEmail, subject, body);
        return Task.CompletedTask;
    }
}
