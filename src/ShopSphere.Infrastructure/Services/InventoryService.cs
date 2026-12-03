using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using ShopSphere.Application.Common;
using ShopSphere.Application.DTOs.Inventory;
using ShopSphere.Application.Interfaces;
using ShopSphere.Domain.Entities;
using ShopSphere.Domain.Enums;
using ShopSphere.Infrastructure.Persistence;

namespace ShopSphere.Infrastructure.Services;

// The ONLY place where stock numbers change.
public class InventoryService : IInventoryService
{
    private readonly AppDbContext _dbContext;
    private readonly IDistributedCache _cache;
    private readonly ILogger<InventoryService> _logger;

    public InventoryService(AppDbContext dbContext, IDistributedCache cache, ILogger<InventoryService> logger)
    {
        _dbContext = dbContext;
        _cache = cache;
        _logger = logger;
    }

    // =====================================================================
    // STOCK CHANGES (atomic)
    // =====================================================================

    public async Task<bool> TryRemoveStockAsync(int productId, int quantity)
    {
        // ONE SQL statement:
        //   UPDATE Products SET StockQuantity = StockQuantity - @qty
        //   WHERE Id = @id AND IsActive = 1 AND StockQuantity >= @qty
        //
        // Why this is safe when 2 customers buy at the same moment:
        // SQL Server locks the row for the first UPDATE. The second UPDATE waits,
        // then checks "StockQuantity >= @qty" again with the NEW number.
        // If there is not enough any more, it updates 0 rows -> we return false.
        // So the stock can never go below zero.
        int rowsUpdated = await _dbContext.Products
            .Where(p => p.Id == productId && p.IsActive && p.StockQuantity >= quantity)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(p => p.StockQuantity, p => p.StockQuantity - quantity));

        if (rowsUpdated > 0)
        {
            await _cache.RemoveAsync($"product:{productId}");
            await CatalogCache.BumpVersionAsync(_cache); // stock is shown in product lists
        }

        return rowsUpdated > 0;
    }

    public async Task AddStockAsync(int productId, int quantity)
    {
        // IgnoreQueryFilters: give stock back even if the product was soft-deleted.
        await _dbContext.Products
            .IgnoreQueryFilters()
            .Where(p => p.Id == productId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(p => p.StockQuantity, p => p.StockQuantity + quantity));

        await _cache.RemoveAsync($"product:{productId}");
        await CatalogCache.BumpVersionAsync(_cache);
    }

    public async Task RecordTransactionAsync(int productId, InventoryTransactionType type, int quantityChange, int? orderId, int userId, string? note)
    {
        // Read the stock number right now (after the change).
        var product = await _dbContext.Products
            .IgnoreQueryFilters()
            .Where(p => p.Id == productId)
            .Select(p => new { p.StockQuantity, p.LowStockThreshold, p.Name })
            .FirstAsync();

        _dbContext.InventoryTransactions.Add(new InventoryTransaction
        {
            ProductId = productId,
            Type = type,
            QuantityChange = quantityChange,
            StockAfter = product.StockQuantity,
            OrderId = orderId,
            Note = note,
            ChangedByUserId = userId
        });

        // Low stock: write a warning in the log. (The email alert is sent by NotificationService after the commit.)
        if (quantityChange < 0 && product.StockQuantity <= product.LowStockThreshold)
        {
            _logger.LogWarning("LOW STOCK: '{ProductName}' (id {ProductId}) has only {Stock} left.",
                product.Name, productId, product.StockQuantity);
        }
    }

    // =====================================================================
    // ADMIN
    // =====================================================================

    public async Task<PagedResult<InventoryItemDto>> GetInventoryAsync(string? search, bool lowStockOnly, int page, int pageSize)
    {
        if (page < 1) page = 1;
        if (pageSize < 1 || pageSize > 50) pageSize = 20;

        var query = _dbContext.Products.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
        {
            string text = search.Trim();
            query = query.Where(p => p.Name.Contains(text) || p.Sku.Contains(text));
        }

        if (lowStockOnly)
        {
            query = query.Where(p => p.StockQuantity <= p.LowStockThreshold);
        }

        int totalCount = await query.CountAsync();

        var products = await query
            .OrderBy(p => p.StockQuantity)   // lowest stock first
            .ThenBy(p => p.Name)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return new PagedResult<InventoryItemDto>
        {
            Items = products.Select(ToItemDto).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            TotalPages = (int)Math.Ceiling(totalCount / (double)pageSize)
        };
    }

    public async Task<List<InventoryTransactionDto>> GetHistoryAsync(int productId)
    {
        return await _dbContext.InventoryTransactions
            .Where(t => t.ProductId == productId)
            .OrderByDescending(t => t.Id)
            .Take(200)
            .Select(t => new InventoryTransactionDto
            {
                Id = t.Id,
                Type = t.Type.ToString(),
                QuantityChange = t.QuantityChange,
                StockAfter = t.StockAfter,
                OrderId = t.OrderId,
                Note = t.Note,
                ChangedByUserId = t.ChangedByUserId,
                CreatedAt = t.CreatedAt
            })
            .ToListAsync();
    }

    public async Task<InventoryReportDto> GetReportAsync()
    {
        var products = _dbContext.Products.AsNoTracking();

        return new InventoryReportDto
        {
            TotalProducts = await products.CountAsync(),
            TotalUnits = await products.SumAsync(p => p.StockQuantity),
            TotalStockValue = await products.SumAsync(p => p.Price * p.StockQuantity),
            LowStockCount = await products.CountAsync(p => p.StockQuantity > 0 && p.StockQuantity <= p.LowStockThreshold),
            OutOfStockCount = await products.CountAsync(p => p.StockQuantity == 0)
        };
    }

    public async Task<ServiceResult<InventoryItemDto>> AdjustStockAsync(int productId, AdjustStockRequest request, int adminUserId)
    {
        if (request.QuantityChange == 0)
        {
            return ServiceResult<InventoryItemDto>.Failure("Quantity change cannot be 0.");
        }

        bool exists = await _dbContext.Products.AnyAsync(p => p.Id == productId);
        if (!exists)
        {
            return ServiceResult<InventoryItemDto>.Failure("Product not found.");
        }

        // Stock change + history row together, or nothing.
        using var transaction = await _dbContext.Database.BeginTransactionAsync();

        if (request.QuantityChange < 0)
        {
            int toRemove = -request.QuantityChange;
            bool removed = await TryRemoveStockAsync(productId, toRemove);
            if (!removed)
            {
                await transaction.RollbackAsync();
                return ServiceResult<InventoryItemDto>.Failure("Not enough stock. Stock cannot go below 0.");
            }
        }
        else
        {
            await AddStockAsync(productId, request.QuantityChange);
        }

        await RecordTransactionAsync(productId, InventoryTransactionType.AdminAdjustment, request.QuantityChange, null, adminUserId, request.Reason);
        await _dbContext.SaveChangesAsync();
        await transaction.CommitAsync();

        _logger.LogInformation("Admin {UserId} changed stock of product {ProductId} by {Change}: {Reason}",
            adminUserId, productId, request.QuantityChange, request.Reason);

        return ServiceResult<InventoryItemDto>.Success(await LoadItemAsync(productId));
    }

    public async Task<ServiceResult<InventoryItemDto>> SetThresholdAsync(int productId, int threshold)
    {
        int rows = await _dbContext.Products
            .Where(p => p.Id == productId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(p => p.LowStockThreshold, threshold));

        if (rows == 0)
        {
            return ServiceResult<InventoryItemDto>.Failure("Product not found.");
        }

        return ServiceResult<InventoryItemDto>.Success(await LoadItemAsync(productId));
    }

    // =====================================================================
    // HELPERS
    // =====================================================================

    private async Task<InventoryItemDto> LoadItemAsync(int productId)
    {
        var product = await _dbContext.Products.AsNoTracking().FirstAsync(p => p.Id == productId);
        return ToItemDto(product);
    }

    private static InventoryItemDto ToItemDto(Product product)
    {
        string status = "OK";
        if (product.StockQuantity == 0)
        {
            status = "Out";
        }
        else if (product.StockQuantity <= product.LowStockThreshold)
        {
            status = "Low";
        }

        return new InventoryItemDto
        {
            ProductId = product.Id,
            ProductName = product.Name,
            Sku = product.Sku,
            IsActive = product.IsActive,
            Price = product.Price,
            StockQuantity = product.StockQuantity,
            LowStockThreshold = product.LowStockThreshold,
            StockStatus = status
        };
    }
}
