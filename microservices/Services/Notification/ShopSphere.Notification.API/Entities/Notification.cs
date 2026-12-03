
namespace ShopSphere.Notifications;

// One row for every email we want to send. It is saved BEFORE sending,
// so we always know what was sent, what failed, and how many tries were made.
public class Notification : BaseEntity
{
    // MICROSERVICES: the RabbitMQ MessageId of the event that made this email.
    // UNIQUE: if the same event comes again (or is retried), we find this row and do not make a second email.
    public Guid? EventId { get; set; }

    // null for emails that are not for a customer (for example the low stock alert to the admin)
    public int? UserId { get; set; }

    public string ToEmail { get; set; } = string.Empty;

    public NotificationType Type { get; set; }

    public string Subject { get; set; } = string.Empty;

    public string Body { get; set; } = string.Empty;

    public NotificationStatus Status { get; set; } = NotificationStatus.Pending;

    // How many times we tried to send it.
    public int Attempts { get; set; }

    public string? LastError { get; set; }

    public DateTime? SentAt { get; set; }
}
