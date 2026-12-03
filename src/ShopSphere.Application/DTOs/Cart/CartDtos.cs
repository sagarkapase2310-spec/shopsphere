using System.ComponentModel.DataAnnotations;

namespace ShopSphere.Application.DTOs.Cart;

// ---------- What the React app sends ----------
// Notice: there is NO price here. The backend always reads the price from the database.

public class AddCartItemRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "Please choose a product.")]
    public int ProductId { get; set; }

    [Range(1, 10, ErrorMessage = "Quantity must be between 1 and 10.")]
    public int Quantity { get; set; }
}

public class UpdateCartItemRequest
{
    [Range(1, 10, ErrorMessage = "Quantity must be between 1 and 10.")]
    public int Quantity { get; set; }
}

// ---------- What the backend sends back ----------

public class CartItemDto
{
    public int ItemId { get; set; }

    public int ProductId { get; set; }

    public string ProductName { get; set; } = string.Empty;

    public string Sku { get; set; } = string.Empty;

    public string? ImageUrl { get; set; }

    public decimal UnitPrice { get; set; }

    public int Quantity { get; set; }

    public decimal LineTotal { get; set; }

    public int AvailableStock { get; set; }

    // false = product is inactive or not enough stock. It is NOT counted in the totals.
    public bool IsAvailable { get; set; }

    // Why the item is not available (shown in the UI).
    public string? Message { get; set; }
}

public class CartDto
{
    public List<CartItemDto> Items { get; set; } = new();

    public int TotalQuantity { get; set; }

    public decimal Subtotal { get; set; }

    public decimal Discount { get; set; }

    public decimal ShippingFee { get; set; }

    public decimal Total { get; set; }

    // true if one or more items have a problem (inactive / not enough stock).
    public bool HasProblems { get; set; }
}
