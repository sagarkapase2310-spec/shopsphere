
namespace ShopSphere.Ordering;

public class Order : BaseEntity
{
    // Example: SS-20261202-000001
    public string OrderNumber { get; set; } = string.Empty;

    public int UserId { get; set; }

    // Copy of the customer details at order time (so staff lists do not need a join).
    public string CustomerName { get; set; } = string.Empty;

    public string CustomerEmail { get; set; } = string.Empty;

    public OrderStatus Status { get; set; } = OrderStatus.Pending;

    // MICROSERVICES: the stock is reserved by the Catalog service a moment AFTER the order is saved.
    // Waiting  = we sent "order.placed", no answer yet
    // Reserved = Catalog took the stock -> the customer can pay
    // Failed   = not enough stock -> the order is cancelled
    public StockStatus StockStatus { get; set; } = StockStatus.Waiting;

    // ----- Money (copied from the cart calculation at order time) -----
    public decimal Subtotal { get; set; }

    public decimal Discount { get; set; }

    public decimal ShippingFee { get; set; }

    public decimal Total { get; set; }

    // ----- Address copies (text). If the customer edits the address later, the order stays the same. -----
    public string ShippingName { get; set; } = string.Empty;

    public string ShippingPhone { get; set; } = string.Empty;

    public string ShippingAddress { get; set; } = string.Empty;

    public string BillingName { get; set; } = string.Empty;

    public string BillingPhone { get; set; } = string.Empty;

    public string BillingAddress { get; set; } = string.Empty;

    // Stock is kept (reserved) for this order until this time.
    // If the order is still not paid by then, it is cancelled and the stock goes back.
    public DateTime? ReservationExpiresAt { get; set; }

    // The "Idempotency-Key" header sent by the app. Same key again = same order, no new order.
    public string? IdempotencyKey { get; set; }

    public List<OrderItem> Items { get; set; } = new();

    public List<OrderStatusHistory> StatusHistory { get; set; } = new();
}
