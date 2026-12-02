using Microsoft.Extensions.Logging;
using ShopSphere.Application.Interfaces;

namespace ShopSphere.Infrastructure.Services;

// A fake email sender: it writes the email to the log instead of sending it.
// Look in the console or the Logs folder to find the email (for example the reset password link).
public class LogEmailService : IEmailService
{
    private readonly ILogger<LogEmailService> _logger;

    public LogEmailService(ILogger<LogEmailService> logger)
    {
        _logger = logger;
    }

    public Task SendAsync(string toEmail, string subject, string body)
    {
        _logger.LogInformation("EMAIL to {ToEmail} | Subject: {Subject} | Body: {Body}", toEmail, subject, body);
        return Task.CompletedTask;
    }
}
