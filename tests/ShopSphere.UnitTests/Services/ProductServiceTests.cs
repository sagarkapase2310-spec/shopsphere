using Microsoft.EntityFrameworkCore;
using Moq;
using ShopSphere.Application.DTOs.Catalog;
using ShopSphere.Application.Interfaces;
using ShopSphere.Domain.Enums;
using ShopSphere.Infrastructure.Services;
using ShopSphere.UnitTests.TestHelpers;

namespace ShopSphere.UnitTests.Services;

// Scenario 3 (unit part): product creation.
public class ProductServiceTests
{
    private static ProductService CreateService(TestDb testDb)
    {
        // The file storage is not used in these tests, so a simple mock is enough.
        var fileStorage = new Mock<IFileStorageService>();
        return new ProductService(testDb.Context, Fakes.Cache(), fileStorage.Object);
    }

    [Fact]
    public async Task Create_saves_the_product_and_writes_the_first_stock_history()
    {
        using var testDb = new TestDb();
        var category = testDb.AddCategory();
        var service = CreateService(testDb);

        var result = await service.CreateAsync(new ProductRequest
        {
            Name = "Galaxy A55",
            Sku = "MOB-SAM-A55",
            Price = 32999,
            StockQuantity = 20,
            CategoryId = category.Id
        });

        Assert.True(result.Succeeded);
        Assert.Equal("Galaxy A55", result.Data!.Name);
        Assert.Equal(20, result.Data.StockQuantity);

        // Every stock change has a history row (Phase 6 rule).
        var history = await testDb.Context.InventoryTransactions.SingleAsync();
        Assert.Equal(InventoryTransactionType.InitialStock, history.Type);
        Assert.Equal(20, history.QuantityChange);
    }

    [Fact]
    public async Task Create_with_a_used_sku_fails()
    {
        using var testDb = new TestDb();
        var category = testDb.AddCategory();
        testDb.AddProduct(category, sku: "MOB-SAM-A55");
        var service = CreateService(testDb);

        var result = await service.CreateAsync(new ProductRequest
        {
            Name = "Another phone",
            Sku = "MOB-SAM-A55",
            Price = 100,
            CategoryId = category.Id
        });

        Assert.False(result.Succeeded);
        Assert.Contains("already used", result.Errors[0]);
    }

    [Fact]
    public async Task Create_with_a_missing_category_fails()
    {
        using var testDb = new TestDb();
        var service = CreateService(testDb);

        var result = await service.CreateAsync(new ProductRequest
        {
            Name = "Phone",
            Sku = "MOB-001",
            Price = 100,
            CategoryId = 999
        });

        Assert.False(result.Succeeded);
        Assert.Equal("Category not found.", result.Errors[0]);
        Assert.Equal(0, await testDb.Context.Products.CountAsync());
    }

    [Fact]
    public async Task Soft_delete_hides_the_product()
    {
        using var testDb = new TestDb();
        var category = testDb.AddCategory();
        var product = testDb.AddProduct(category);
        var service = CreateService(testDb);

        var result = await service.DeleteAsync(product.Id);

        Assert.True(result.Succeeded);
        Assert.Null(await service.GetByIdAsync(product.Id, includeInactive: true));

        // The row is still in the table (soft delete).
        Assert.True(await testDb.Context.Products.IgnoreQueryFilters().AnyAsync(p => p.Id == product.Id && p.IsDeleted));
    }
}
