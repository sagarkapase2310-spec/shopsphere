
namespace ShopSphere.Ordering;

// Each customer has one cart.
public class Cart : BaseEntity
{
    public int UserId { get; set; }

    // MICROSERVICES: a copy of the customer's email and name (taken from the JWT when they add an item),
    // so the "abandoned cart" reminder does not need to ask the Identity service.
    public string CustomerEmail { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;

    public List<CartItem> Items { get; set; } = new();

    // When we last sent an "items are waiting in your cart" email (to not send it again and again).
    public DateTime? LastReminderSentAt { get; set; }
}
