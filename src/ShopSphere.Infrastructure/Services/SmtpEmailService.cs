using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Options;
using ShopSphere.Application.Interfaces;
using ShopSphere.Infrastructure.Settings;

namespace ShopSphere.Infrastructure.Services;

// Sends real emails with SMTP (Gmail, Mailtrap, Outlook, ...).
// Used only when EmailSettings:SmtpHost is set.
public class SmtpEmailService : IEmailService
{
    private readonly EmailSettings _settings;

    public SmtpEmailService(IOptions<EmailSettings> settings)
    {
        _settings = settings.Value;
    }

    public async Task SendAsync(string toEmail, string subject, string body)
    {
        using var message = new MailMessage(_settings.FromEmail, toEmail, subject, body);

        using var client = new SmtpClient(_settings.SmtpHost, _settings.SmtpPort)
        {
            EnableSsl = _settings.EnableSsl,
            Credentials = new NetworkCredential(_settings.SmtpUser, _settings.SmtpPassword)
        };

        // If this throws, the Hangfire job fails and is retried.
        await client.SendMailAsync(message);
    }
}
