namespace ShopSphere.Contracts;

// An "event" = a message that says "something HAS happened".
// The service that publishes it does not know (and does not care) who listens.
// Events are sent as JSON. Keep them simple: only ids, names, numbers and text.

// =====================================================================
// IDENTITY SERVICE
// =====================================================================

public class UserRegisteredEvent
{
    public int UserId { get; set; }
    public string Email { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
}

public class PasswordResetRequestedEvent
{
    public int UserId { get; set; }
    public string Email { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string ResetLink { get; set; } = string.Empty;
}

// =====================================================================
// ORDER SERVICE
// =====================================================================

// Step 1 of the order "saga": a new order was saved. Catalog must now reserve the stock.
public class OrderPlacedEvent
{
    public int OrderId { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public int UserId { get; set; }
    public List<OrderPlacedItem> Items { get; set; } = new();
}

public class OrderPlacedItem
{
    public int ProductId { get; set; }
    public int Quantity { get; set; }
}

// Sent every time the order status changes.
// OldStatus = "" means: this is a brand new order (stock was reserved, the customer can now pay).
// Who listens: Notification (emails), Catalog (gives stock back on Cancelled / PaymentFailed),
//              Payment (Cash on Delivery is "paid" when the order is Delivered).
public class OrderStatusChangedEvent
{
    public int OrderId { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public int UserId { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public string CustomerEmail { get; set; } = string.Empty;
    public string ShippingAddress { get; set; } = string.Empty;
    public decimal Total { get; set; }
    public string OldStatus { get; set; } = string.Empty;
    public string NewStatus { get; set; } = string.Empty;
    public string? Note { get; set; }
    public int ChangedByUserId { get; set; }
    public List<OrderEventItem> Items { get; set; } = new();
}

public class OrderEventItem
{
    public int ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public int Quantity { get; set; }
}

public class CartAbandonedEvent
{
    public int UserId { get; set; }
    public string Email { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public List<string> ProductNames { get; set; } = new();
}

// =====================================================================
// CATALOG SERVICE
// =====================================================================

// Step 2 of the saga (success): all items of the order are reserved.
public class StockReservedEvent
{
    public int OrderId { get; set; }
}

// Step 2 of the saga (failure): not enough stock. Nothing was reserved.
public class StockReservationFailedEvent
{
    public int OrderId { get; set; }
    public string Reason { get; set; } = string.Empty;
}

public class LowStockEvent
{
    public int ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public int StockQuantity { get; set; }
    public int LowStockThreshold { get; set; }
}

// =====================================================================
// PAYMENT SERVICE
// =====================================================================

public class CashOnDeliverySelectedEvent
{
    public int OrderId { get; set; }
    public int PaymentId { get; set; }
    public int UserId { get; set; }
}

public class PaymentSucceededEvent
{
    public int OrderId { get; set; }
    public int PaymentId { get; set; }
    public decimal Amount { get; set; }
    public string Method { get; set; } = string.Empty;
}

public class PaymentFailedEvent
{
    public int OrderId { get; set; }
    public int PaymentId { get; set; }
    public string Reason { get; set; } = string.Empty;
}

public class PaymentRefundedEvent
{
    public int OrderId { get; set; }
    public int PaymentId { get; set; }
    public decimal Amount { get; set; }
    public int RefundedByUserId { get; set; }
}
