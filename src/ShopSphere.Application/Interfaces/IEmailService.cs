namespace ShopSphere.Application.Interfaces;

// Sends emails. For now the email is only written to the log.
// Real email sending will come in Phase 7 (Notifications).
public interface IEmailService
{
    Task SendAsync(string toEmail, string subject, string body);
}
