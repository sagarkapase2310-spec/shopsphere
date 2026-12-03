using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using ShopSphere.Application.DTOs.Inventory;
using ShopSphere.Domain.Entities;
using ShopSphere.Domain.Enums;
using ShopSphere.Infrastructure.Persistence;
using ShopSphere.Infrastructure.Services;

namespace ShopSphere.IntegrationTests;

// Phase 6 acceptance test (PRD):
// "A product has 10 units. Two customers try to buy 7 units each at the same time.
//  Only one of them can reserve the stock. The other must get a 'not enough stock' error."
//
// These tests use a real SQL Server, because the safety comes from SQL Server row locks.
// If no connection string is found, the tests are SKIPPED (not failed).
public class InventoryConcurrencyTests
{
    private const string SkipMessage =
        "No SQL Server connection. Set the API user-secret 'ConnectionStrings:SQLServerConn' or the env variable SHOPSPHERE_TEST_DB.";

    [SkippableFact]
    public async Task Two_customers_buy_7_of_10_at_the_same_time_only_one_succeeds()
    {
        // ---------- Arrange ----------
        string? connectionString = TestDatabase.GetConnectionString();
        Skip.If(connectionString == null, SkipMessage);

        await TestDatabase.ResetAsync(connectionString!);
        int productId = await CreateProductAsync(connectionString!, stock: 10);

        // ---------- Act ----------
        // Two "customers" = two separate DbContexts (like two separate HTTP requests).
        // Both start at the same moment.
        Task<bool> customerA = TryBuyAsync(connectionString!, productId, quantity: 7);
        Task<bool> customerB = TryBuyAsync(connectionString!, productId, quantity: 7);

        bool[] results = await Task.WhenAll(customerA, customerB);

        // ---------- Assert ----------
        // Exactly ONE customer got the stock.
        Assert.Equal(1, results.Count(ok => ok));
        Assert.Equal(1, results.Count(ok => !ok));

        await using var db = TestDatabase.CreateContext(connectionString!);
        var product = await db.Products.AsNoTracking().FirstAsync(p => p.Id == productId);

        // 10 - 7 = 3. Never 10 - 14 = -4.
        Assert.Equal(3, product.StockQuantity);

        // Every stock change has a history row: 1 initial + 1 order.
        var history = await db.InventoryTransactions.Where(t => t.ProductId == productId).ToListAsync();
        Assert.Equal(2, history.Count);
        Assert.Single(history, t => t.Type == InventoryTransactionType.OrderPlaced && t.QuantityChange == -7 && t.StockAfter == 3);
    }

    [SkippableFact]
    public async Task Admin_cannot_make_stock_go_below_zero()
    {
        string? connectionString = TestDatabase.GetConnectionString();
        Skip.If(connectionString == null, SkipMessage);

        await TestDatabase.ResetAsync(connectionString!);
        int productId = await CreateProductAsync(connectionString!, stock: 10);

        await using var db = TestDatabase.CreateContext(connectionString!);
        var inventory = CreateInventoryService(db);

        var result = await inventory.AdjustStockAsync(productId,
            new AdjustStockRequest { QuantityChange = -11, Reason = "Test" }, adminUserId: 1);

        Assert.False(result.Succeeded);

        var product = await db.Products.AsNoTracking().FirstAsync(p => p.Id == productId);
        Assert.Equal(10, product.StockQuantity);

        // No history row for a change that did not happen (only the initial one).
        Assert.Equal(1, await db.InventoryTransactions.CountAsync(t => t.ProductId == productId));
    }

    [SkippableFact]
    public async Task Admin_adjustment_changes_stock_and_writes_history()
    {
        string? connectionString = TestDatabase.GetConnectionString();
        Skip.If(connectionString == null, SkipMessage);

        await TestDatabase.ResetAsync(connectionString!);
        int productId = await CreateProductAsync(connectionString!, stock: 10);

        await using var db = TestDatabase.CreateContext(connectionString!);
        var inventory = CreateInventoryService(db);

        var result = await inventory.AdjustStockAsync(productId,
            new AdjustStockRequest { QuantityChange = 5, Reason = "New delivery" }, adminUserId: 1);

        Assert.True(result.Succeeded);
        Assert.Equal(15, result.Data!.StockQuantity);

        var last = await db.InventoryTransactions.OrderByDescending(t => t.Id).FirstAsync();
        Assert.Equal(InventoryTransactionType.AdminAdjustment, last.Type);
        Assert.Equal(5, last.QuantityChange);
        Assert.Equal(15, last.StockAfter);
    }

    // ================= helpers =================

    // Does what OrderService does when an order is placed:
    // transaction -> take stock -> write history -> (wait a bit, like real work) -> commit.
    private static async Task<bool> TryBuyAsync(string connectionString, int productId, int quantity)
    {
        await using var db = TestDatabase.CreateContext(connectionString);
        var inventory = CreateInventoryService(db);

        await using var transaction = await db.Database.BeginTransactionAsync();

        bool reserved = await inventory.TryRemoveStockAsync(productId, quantity);
        if (!reserved)
        {
            await transaction.RollbackAsync();
            return false; // "not enough stock"
        }

        await inventory.RecordTransactionAsync(productId, InventoryTransactionType.OrderPlaced, -quantity, null, 1, "Test order");
        await db.SaveChangesAsync();

        // Keep the transaction open a little, so the other customer really runs "at the same time".
        await Task.Delay(300);

        await transaction.CommitAsync();
        return true;
    }

    private static async Task<int> CreateProductAsync(string connectionString, int stock)
    {
        await using var db = TestDatabase.CreateContext(connectionString);

        var category = new Category { Name = "Test category" };
        var product = new Product { Name = "Test phone", Sku = "TEST-001", Price = 1000, StockQuantity = stock, Category = category };
        db.Products.Add(product);
        await db.SaveChangesAsync();

        db.InventoryTransactions.Add(new InventoryTransaction
        {
            ProductId = product.Id,
            Type = InventoryTransactionType.InitialStock,
            QuantityChange = stock,
            StockAfter = stock
        });
        await db.SaveChangesAsync();

        return product.Id;
    }

    private static InventoryService CreateInventoryService(AppDbContext db)
    {
        IDistributedCache cache = new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions()));
        return new InventoryService(db, cache, NullLogger<InventoryService>.Instance);
    }
}
