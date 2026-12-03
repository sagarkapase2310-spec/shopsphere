namespace ShopSphere.Application.DTOs.Notifications;

// One row on the admin Notifications page.
public class NotificationDto
{
    public int Id { get; set; }
    public int? UserId { get; set; }
    public string ToEmail { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public int Attempts { get; set; }
    public string? LastError { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? SentAt { get; set; }
}
