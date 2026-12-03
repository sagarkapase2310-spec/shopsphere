using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;

namespace ShopSphere.Catalog;

// The ONLY place where stock numbers change.
public class InventoryService
{
    private readonly CatalogDbContext _dbContext;
    private readonly IDistributedCache _cache;
    private readonly ILogger<InventoryService> _logger;

    public InventoryService(CatalogDbContext dbContext, IDistributedCache cache, ILogger<InventoryService> logger)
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

        // Stock went down -> maybe tell the admin (event -> Notification service sends the email).
        if (request.QuantityChange < 0)
        {
            await AddLowStockEventIfNeededAsync(productId, -request.QuantityChange);
        }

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
    // SAGA STEPS (called by OrderEventsConsumer when a RabbitMQ message arrives)
    // =====================================================================

    // order.placed -> take the stock for ALL items, or for NONE of them.
    // Then publish stock-reserved or stock-reservation-failed (through the outbox, same transaction).
    public async Task ReserveStockForOrderAsync(OrderPlacedEvent orderEvent)
    {
        // Already reserved for this order? (the same event can come twice) -> just say "reserved" again.
        bool alreadyReserved = await _dbContext.InventoryTransactions
            .AnyAsync(t => t.OrderId == orderEvent.OrderId && t.Type == InventoryTransactionType.OrderPlaced);
        if (alreadyReserved)
        {
            _dbContext.OutboxMessages.Add(OutboxMessage.Create(RoutingKeys.StockReserved, new StockReservedEvent { OrderId = orderEvent.OrderId }));
            await _dbContext.SaveChangesAsync();
            return;
        }

        using var transaction = await _dbContext.Database.BeginTransactionAsync();

        foreach (var item in orderEvent.Items)
        {
            // Same safe single UPDATE as in the monolith (stock can never go below 0).
            bool removed = await TryRemoveStockAsync(item.ProductId, item.Quantity);
            if (!removed)
            {
                // Not enough stock -> undo everything we took for this order.
                await transaction.RollbackAsync();
                _dbContext.ChangeTracker.Clear();

                string productName = await _dbContext.Products.IgnoreQueryFilters()
                    .Where(p => p.Id == item.ProductId)
                    .Select(p => p.Name)
                    .FirstOrDefaultAsync() ?? $"Product {item.ProductId}";

                _logger.LogWarning("Order {OrderNumber}: not enough stock for '{Product}'.", orderEvent.OrderNumber, productName);

                _dbContext.OutboxMessages.Add(OutboxMessage.Create(RoutingKeys.StockReservationFailed, new StockReservationFailedEvent
                {
                    OrderId = orderEvent.OrderId,
                    Reason = $"Sorry, '{productName}' does not have enough stock any more."
                }));
                await _dbContext.SaveChangesAsync();
                return;
            }
        }

        // All items reserved -> write the stock history and low stock alerts.
        foreach (var item in orderEvent.Items)
        {
            await RecordTransactionAsync(item.ProductId, InventoryTransactionType.OrderPlaced, -item.Quantity,
                orderEvent.OrderId, orderEvent.UserId, $"Order {orderEvent.OrderNumber}");
            await AddLowStockEventIfNeededAsync(item.ProductId, item.Quantity);
        }

        _dbContext.OutboxMessages.Add(OutboxMessage.Create(RoutingKeys.StockReserved, new StockReservedEvent { OrderId = orderEvent.OrderId }));

        await _dbContext.SaveChangesAsync();
        await transaction.CommitAsync();

        _logger.LogInformation("Stock reserved for order {OrderNumber}.", orderEvent.OrderNumber);
    }

    // order.status-changed to Cancelled / PaymentFailed -> give the stock back.
    // This is the "COMPENSATION" step of the saga: undo an earlier step.
    public async Task ReleaseStockForOrderAsync(int orderId, string orderNumber, string newStatus, int changedByUserId)
    {
        // What did we take for this order? (read from our own stock history)
        var reserved = await _dbContext.InventoryTransactions
            .Where(t => t.OrderId == orderId && t.Type == InventoryTransactionType.OrderPlaced)
            .ToListAsync();

        bool alreadyReleased = await _dbContext.InventoryTransactions
            .AnyAsync(t => t.OrderId == orderId && t.Type == InventoryTransactionType.OrderReleased);

        // Nothing taken (stock check failed) or already given back -> nothing to do.
        if (reserved.Count == 0 || alreadyReleased)
        {
            return;
        }

        using var transaction = await _dbContext.Database.BeginTransactionAsync();

        foreach (var row in reserved)
        {
            int quantity = -row.QuantityChange;   // OrderPlaced rows are negative
            await AddStockAsync(row.ProductId, quantity);
            await RecordTransactionAsync(row.ProductId, InventoryTransactionType.OrderReleased, quantity,
                orderId, changedByUserId, $"Order {orderNumber} {newStatus}");
        }

        await _dbContext.SaveChangesAsync();
        await transaction.CommitAsync();

        _logger.LogInformation("Stock given back for order {OrderNumber} ({Status}).", orderNumber, newStatus);
    }

    // Adds a "low stock" event when THIS change pushed the stock to (or below) the limit
    // (before: above the limit, now: at or below it). So we do not alert on every sale.
    private async Task AddLowStockEventIfNeededAsync(int productId, int quantityRemoved)
    {
        var product = await _dbContext.Products
            .AsNoTracking()
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(p => p.Id == productId);

        if (product == null)
        {
            return;
        }

        int stockBefore = product.StockQuantity + quantityRemoved;
        bool crossedLimit = stockBefore > product.LowStockThreshold && product.StockQuantity <= product.LowStockThreshold;

        if (crossedLimit)
        {
            _dbContext.OutboxMessages.Add(OutboxMessage.Create(RoutingKeys.LowStock, new LowStockEvent
            {
                ProductId = product.Id,
                ProductName = product.Name,
                Sku = product.Sku,
                StockQuantity = product.StockQuantity,
                LowStockThreshold = product.LowStockThreshold
            }));
        }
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
