using System.ComponentModel.DataAnnotations;

namespace ShopSphere.Ordering;

// ---------- Requests ----------

public class PlaceOrderRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "Please choose a shipping address.")]
    public int ShippingAddressId { get; set; }

    // null = same as the shipping address
    public int? BillingAddressId { get; set; }
}

public class ChangeOrderStatusRequest
{
    // The new status as text, for example "Confirmed"
    [Required(ErrorMessage = "Status is required.")]
    public string Status { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? Note { get; set; }
}

public class CancelOrderRequest
{
    [MaxLength(500)]
    public string? Reason { get; set; }
}

// ---------- Responses ----------

// One row in "My orders" or the admin order list.
public class OrderListItemDto
{
    public int Id { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public decimal Total { get; set; }
    public int ItemCount { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public string CustomerEmail { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}

public class OrderItemDto
{
    public int ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public decimal UnitPrice { get; set; }
    public int Quantity { get; set; }
    public decimal LineTotal { get; set; }
}

public class OrderHistoryDto
{
    public string Status { get; set; } = string.Empty;
    public string? Note { get; set; }
    public DateTime ChangedAt { get; set; }
}

public class OrderDetailsDto
{
    public int Id { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;

    // "Waiting", "Reserved" or "Failed" (the Catalog service reserves the stock a moment after the order is placed).
    public string StockStatus { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }

    public string CustomerName { get; set; } = string.Empty;
    public string CustomerEmail { get; set; } = string.Empty;

    public decimal Subtotal { get; set; }
    public decimal Discount { get; set; }
    public decimal ShippingFee { get; set; }
    public decimal Total { get; set; }

    public string ShippingName { get; set; } = string.Empty;
    public string ShippingPhone { get; set; } = string.Empty;
    public string ShippingAddress { get; set; } = string.Empty;
    public string BillingName { get; set; } = string.Empty;
    public string BillingPhone { get; set; } = string.Empty;
    public string BillingAddress { get; set; } = string.Empty;

    public List<OrderItemDto> Items { get; set; } = new();
    public List<OrderHistoryDto> History { get; set; } = new();

    // Helpers for the UI, so React does not need to know the rules.
    public bool CanCancel { get; set; }
    public List<string> AllowedNextStatuses { get; set; } = new();
}
