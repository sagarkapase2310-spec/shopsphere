using ShopSphere.Domain.Common;

namespace ShopSphere.Domain.Entities;

// Each customer has one cart.
public class Cart : BaseEntity
{
    public int UserId { get; set; }

    public List<CartItem> Items { get; set; } = new();

    // When we last sent an "items are waiting in your cart" email (to not send it again and again).
    public DateTime? LastReminderSentAt { get; set; }
}
