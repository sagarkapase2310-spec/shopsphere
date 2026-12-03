using Microsoft.EntityFrameworkCore;
using ShopSphere.Application.DTOs.Inventory;
using ShopSphere.UnitTests.TestHelpers;

namespace ShopSphere.UnitTests.Services;

// Scenario 6: not enough inventory.
public class InventoryServiceTests
{
    [Fact]
    public async Task Taking_more_than_the_stock_fails_and_stock_does_not_change()
    {
        using var testDb = new TestDb();
        var product = testDb.AddProduct(testDb.AddCategory(), stock: 5);
        var inventory = Fakes.InventoryService(testDb.Context);

        bool removed = await inventory.TryRemoveStockAsync(product.Id, 6);

        Assert.False(removed);
        var stock = await testDb.Context.Products.AsNoTracking().Where(p => p.Id == product.Id).Select(p => p.StockQuantity).FirstAsync();
        Assert.Equal(5, stock);
    }

    [Fact]
    public async Task Taking_exactly_the_stock_works_and_leaves_zero()
    {
        using var testDb = new TestDb();
        var product = testDb.AddProduct(testDb.AddCategory(), stock: 5);
        var inventory = Fakes.InventoryService(testDb.Context);

        bool removed = await inventory.TryRemoveStockAsync(product.Id, 5);

        Assert.True(removed);
        var stock = await testDb.Context.Products.AsNoTracking().Where(p => p.Id == product.Id).Select(p => p.StockQuantity).FirstAsync();
        Assert.Equal(0, stock);
    }

    [Fact]
    public async Task Admin_adjustment_of_zero_is_rejected()
    {
        using var testDb = new TestDb();
        var product = testDb.AddProduct(testDb.AddCategory(), stock: 5);
        var inventory = Fakes.InventoryService(testDb.Context);

        var result = await inventory.AdjustStockAsync(product.Id, new AdjustStockRequest { QuantityChange = 0, Reason = "x" }, adminUserId: 1);

        Assert.False(result.Succeeded);
        Assert.Equal("Quantity change cannot be 0.", result.Errors[0]);
    }
}
