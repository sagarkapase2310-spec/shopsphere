using ShopSphere.Application.DTOs.Cart;
using ShopSphere.UnitTests.TestHelpers;

namespace ShopSphere.UnitTests.Services;

// Scenario 5: cart quantity updates.  Scenario 6: not enough inventory.
public class CartServiceTests
{
    [Fact]
    public async Task Adding_the_same_product_twice_increases_the_quantity()
    {
        using var testDb = new TestDb();
        var user = testDb.AddUser();
        var product = testDb.AddProduct(testDb.AddCategory(), price: 500, stock: 10);
        var cart = Fakes.CartService(testDb.Context);

        await cart.AddItemAsync(user.Id, new AddCartItemRequest { ProductId = product.Id, Quantity = 1 });
        var result = await cart.AddItemAsync(user.Id, new AddCartItemRequest { ProductId = product.Id, Quantity = 2 });

        Assert.True(result.Succeeded);
        var item = Assert.Single(result.Data!.Items);
        Assert.Equal(3, item.Quantity);
        Assert.Equal(1500, item.LineTotal);
    }

    [Fact]
    public async Task Updating_the_quantity_recalculates_the_totals()
    {
        using var testDb = new TestDb();
        var user = testDb.AddUser();
        var product = testDb.AddProduct(testDb.AddCategory(), price: 500, stock: 10);
        var cart = Fakes.CartService(testDb.Context);

        var added = await cart.AddItemAsync(user.Id, new AddCartItemRequest { ProductId = product.Id, Quantity = 1 });

        // 1 x 500 = 500 -> below ₹999, so shipping is ₹49
        Assert.Equal(500, added.Data!.Subtotal);
        Assert.Equal(49, added.Data.ShippingFee);
        Assert.Equal(549, added.Data.Total);

        var updated = await cart.UpdateItemAsync(user.Id, added.Data.Items[0].ItemId, new UpdateCartItemRequest { Quantity = 4 });

        // 4 x 500 = 2000 -> free shipping, no discount (below ₹10,000)
        Assert.True(updated.Succeeded);
        Assert.Equal(2000, updated.Data!.Subtotal);
        Assert.Equal(0, updated.Data.ShippingFee);
        Assert.Equal(0, updated.Data.Discount);
        Assert.Equal(2000, updated.Data.Total);
    }

    [Fact]
    public async Task Discount_is_5_percent_from_10000()
    {
        using var testDb = new TestDb();
        var user = testDb.AddUser();
        var product = testDb.AddProduct(testDb.AddCategory(), price: 5000, stock: 10);
        var cart = Fakes.CartService(testDb.Context);

        var result = await cart.AddItemAsync(user.Id, new AddCartItemRequest { ProductId = product.Id, Quantity = 2 });

        Assert.Equal(10000, result.Data!.Subtotal);
        Assert.Equal(500, result.Data.Discount);
        Assert.Equal(9500, result.Data.Total);
    }

    [Fact]
    public async Task Cannot_add_more_than_the_stock()
    {
        using var testDb = new TestDb();
        var user = testDb.AddUser();
        var product = testDb.AddProduct(testDb.AddCategory(), stock: 3);
        var cart = Fakes.CartService(testDb.Context);

        var result = await cart.AddItemAsync(user.Id, new AddCartItemRequest { ProductId = product.Id, Quantity = 4 });

        Assert.False(result.Succeeded);
        Assert.Equal("Only 3 left in stock.", result.Errors[0]);
    }

    [Fact]
    public async Task Cannot_add_an_inactive_product()
    {
        using var testDb = new TestDb();
        var user = testDb.AddUser();
        var product = testDb.AddProduct(testDb.AddCategory(), isActive: false);
        var cart = Fakes.CartService(testDb.Context);

        var result = await cart.AddItemAsync(user.Id, new AddCartItemRequest { ProductId = product.Id, Quantity = 1 });

        Assert.False(result.Succeeded);
        Assert.Equal("This product is not available.", result.Errors[0]);
    }

    [Fact]
    public async Task Item_becomes_unavailable_when_stock_goes_down_and_is_not_counted()
    {
        using var testDb = new TestDb();
        var user = testDb.AddUser();
        var product = testDb.AddProduct(testDb.AddCategory(), price: 500, stock: 10);
        var cart = Fakes.CartService(testDb.Context);
        await cart.AddItemAsync(user.Id, new AddCartItemRequest { ProductId = product.Id, Quantity = 5 });

        // Someone else bought most of the stock.
        product.StockQuantity = 2;
        await testDb.Context.SaveChangesAsync();

        var result = await cart.GetCartAsync(user.Id);

        Assert.True(result.HasProblems);
        Assert.False(result.Items[0].IsAvailable);
        Assert.Equal(0, result.Total);
    }
}
