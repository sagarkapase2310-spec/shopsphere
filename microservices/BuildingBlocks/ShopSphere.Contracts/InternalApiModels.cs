namespace ShopSphere.Contracts;

// Classes used by the INTERNAL HTTP APIs (one service calls another service directly).
//
// When do we use HTTP and when RabbitMQ?
//   - HTTP  (synchronous)  : "I need an answer NOW to continue."  Example: the cart needs today's price of a product.
//   - Event (asynchronous) : "Something happened, whoever cares can react later." Example: order placed -> reserve stock.

// Catalog -> Order (cart prices, order snapshot)
public class ProductInfo
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public int StockQuantity { get; set; }
    public bool IsActive { get; set; }
    public bool IsDeleted { get; set; }
    public string? MainImageUrl { get; set; }
}

public class ProductLookupRequest
{
    public List<int> ProductIds { get; set; } = new();
}

// Catalog -> Order (admin dashboard)
public class LowStockProductDto
{
    public int ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public int StockQuantity { get; set; }
    public int LowStockThreshold { get; set; }
}

// Order -> Payment (is this order payable? who owns it?)
public class OrderSummary
{
    public int Id { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public int UserId { get; set; }
    public string Status { get; set; } = string.Empty;
    public string StockStatus { get; set; } = string.Empty;
    public decimal Total { get; set; }
}

// Every report uses the SAME simple shape: a title, columns and rows.
// (Order service builds most reports; the inventory report comes from the Catalog service.)
public class ReportColumn
{
    public string Name { get; set; } = string.Empty;

    // "text", "number", "money" or "date" -> tells the UI how to format the value.
    public string Type { get; set; } = "text";
}

public class ReportResult
{
    public string Title { get; set; } = string.Empty;
    public List<ReportColumn> Columns { get; set; } = new();

    // Each row has one value per column (same order as Columns).
    public List<object?[]> Rows { get; set; } = new();
}
