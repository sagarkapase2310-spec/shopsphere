using ShopSphere.Application.Common;
using ShopSphere.Application.DTOs.Inventory;
using ShopSphere.Domain.Enums;

namespace ShopSphere.Application.Interfaces;

public interface IInventoryService
{
    // ----- Used by other services (OrderService) -----

    // Takes stock away in ONE safe SQL statement. Returns false if there is not enough stock.
    Task<bool> TryRemoveStockAsync(int productId, int quantity);

    // Gives stock back in ONE safe SQL statement.
    Task AddStockAsync(int productId, int quantity);

    // Adds a history row. It is saved by the caller's SaveChangesAsync (same transaction).
    Task RecordTransactionAsync(int productId, InventoryTransactionType type, int quantityChange, int? orderId, int userId, string? note);

    // ----- Admin pages -----
    Task<PagedResult<InventoryItemDto>> GetInventoryAsync(string? search, bool lowStockOnly, int page, int pageSize);

    Task<List<InventoryTransactionDto>> GetHistoryAsync(int productId);

    Task<InventoryReportDto> GetReportAsync();

    Task<ServiceResult<InventoryItemDto>> AdjustStockAsync(int productId, AdjustStockRequest request, int adminUserId);

    Task<ServiceResult<InventoryItemDto>> SetThresholdAsync(int productId, int threshold);
}
