using System.ComponentModel.DataAnnotations;

namespace ShopSphere.Application.DTOs.Inventory;

// One row on the admin Inventory page.
public class InventoryItemDto
{
    public int ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public decimal Price { get; set; }
    public int StockQuantity { get; set; }
    public int LowStockThreshold { get; set; }

    // "OK", "Low" or "Out"
    public string StockStatus { get; set; } = string.Empty;
}

public class InventoryTransactionDto
{
    public int Id { get; set; }
    public string Type { get; set; } = string.Empty;
    public int QuantityChange { get; set; }
    public int StockAfter { get; set; }
    public int? OrderId { get; set; }
    public string? Note { get; set; }
    public int ChangedByUserId { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class InventoryReportDto
{
    public int TotalProducts { get; set; }
    public int TotalUnits { get; set; }
    public decimal TotalStockValue { get; set; }   // sum of price × stock
    public int LowStockCount { get; set; }
    public int OutOfStockCount { get; set; }
}

public class AdjustStockRequest
{
    // +20 = add 20 pieces, -3 = remove 3 pieces. 0 is not allowed.
    [Range(-100000, 100000, ErrorMessage = "Quantity change must be between -100000 and 100000.")]
    public int QuantityChange { get; set; }

    [Required(ErrorMessage = "Please give a reason (for example: new delivery, damaged).")]
    [MaxLength(500)]
    public string Reason { get; set; } = string.Empty;
}

public class SetThresholdRequest
{
    [Range(0, 100000, ErrorMessage = "Low stock limit must be 0 or more.")]
    public int LowStockThreshold { get; set; }
}
