using Microsoft.EntityFrameworkCore;
using Moq;
using ShopSphere.Application.DTOs.Cart;
using ShopSphere.Application.DTOs.Orders;
using ShopSphere.Domain.Enums;
using ShopSphere.UnitTests.TestHelpers;

namespace ShopSphere.UnitTests.Services;

// Scenario 10: order cancellation. Also: placing an order takes stock, and fails when stock is gone.
public class OrderServiceTests
{
    // Puts one product in the cart of a new customer and places the order.
    private static async Task<(TestDb testDb, Mock<ShopSphere.Application.Interfaces.INotificationService> notifications, int userId, int productId, OrderDetailsDto order)>
        PlaceOrderAsync(int stock = 10, int quantity = 2)
    {
        var testDb = new TestDb();
        var user = testDb.AddUser();
        var address = testDb.AddAddress(user.Id);
        var product = testDb.AddProduct(testDb.AddCategory(), price: 500, stock: stock);

        var notifications = Fakes.Notifications();
        var cart = Fakes.CartService(testDb.Context);
        await cart.AddItemAsync(user.Id, new AddCartItemRequest { ProductId = product.Id, Quantity = quantity });

        var orders = Fakes.OrderService(testDb.Context, notifications);
        var result = await orders.PlaceOrderAsync(user.Id, new PlaceOrderRequest { ShippingAddressId = address.Id }, "key-1");

        Assert.True(result.Succeeded, result.Errors.FirstOrDefault());
        return (testDb, notifications, user.Id, product.Id, result.Data!);
    }

    private static async Task<int> StockOf(TestDb testDb, int productId)
    {
        return await testDb.Context.Products.AsNoTracking().Where(p => p.Id == productId).Select(p => p.StockQuantity).FirstAsync();
    }

    [Fact]
    public async Task Placing_an_order_takes_the_stock_and_empties_the_cart()
    {
        var (testDb, notifications, userId, productId, order) = await PlaceOrderAsync(stock: 10, quantity: 2);
        using (testDb)
        {
            Assert.Equal("Pending", order.Status);
            Assert.StartsWith("SS-", order.OrderNumber);
            Assert.Equal(8, await StockOf(testDb, productId));
            Assert.Equal(0, await testDb.Context.CartItems.CountAsync());

            // An "order placed" email was queued (but not sent by this code).
            notifications.Verify(n => n.QueueOrderEmailAsync(order.Id, NotificationType.OrderPlaced), Times.Once);
        }
    }

    [Fact]
    public async Task Customer_cancels_a_pending_order_and_the_stock_comes_back()
    {
        var (testDb, notifications, userId, productId, order) = await PlaceOrderAsync(stock: 10, quantity: 2);
        using (testDb)
        {
            var orders = Fakes.OrderService(testDb.Context, notifications);

            var result = await orders.CancelOrderAsync(order.Id, userId, isStaff: false, reason: "Changed my mind");

            Assert.True(result.Succeeded);
            Assert.Equal("Cancelled", result.Data!.Status);
            Assert.Equal(10, await StockOf(testDb, productId));

            // History: placed (-2) and released (+2)
            var changes = await testDb.Context.InventoryTransactions.Select(t => t.QuantityChange).ToListAsync();
            Assert.Contains(-2, changes);
            Assert.Contains(2, changes);

            notifications.Verify(n => n.QueueOrderEmailAsync(order.Id, NotificationType.OrderCancelled), Times.Once);
        }
    }

    [Fact]
    public async Task Customer_cannot_cancel_a_processing_order()
    {
        var (testDb, notifications, userId, productId, order) = await PlaceOrderAsync();
        using (testDb)
        {
            var orders = Fakes.OrderService(testDb.Context, notifications);
            await orders.ChangeStatusAsync(order.Id, 99, new ChangeOrderStatusRequest { Status = "Confirmed" });
            await orders.ChangeStatusAsync(order.Id, 99, new ChangeOrderStatusRequest { Status = "Processing" });

            var result = await orders.CancelOrderAsync(order.Id, userId, isStaff: false, reason: null);

            Assert.False(result.Succeeded);
            Assert.Contains("cannot be cancelled", result.Errors[0]);
        }
    }

    [Fact]
    public async Task Another_customer_cannot_cancel_my_order()
    {
        var (testDb, notifications, userId, productId, order) = await PlaceOrderAsync();
        using (testDb)
        {
            var orders = Fakes.OrderService(testDb.Context, notifications);

            var result = await orders.CancelOrderAsync(order.Id, userId: 12345, isStaff: false, reason: null);

            Assert.False(result.Succeeded);
            Assert.Equal("Order not found.", result.Errors[0]);
        }
    }

    [Fact]
    public async Task Order_fails_when_stock_is_gone_after_adding_to_cart()
    {
        using var testDb = new TestDb();
        var user = testDb.AddUser();
        var address = testDb.AddAddress(user.Id);
        var product = testDb.AddProduct(testDb.AddCategory(), stock: 5);
        var cart = Fakes.CartService(testDb.Context);
        await cart.AddItemAsync(user.Id, new AddCartItemRequest { ProductId = product.Id, Quantity = 3 });

        // Before checkout, the stock goes down to 1.
        product.StockQuantity = 1;
        await testDb.Context.SaveChangesAsync();

        var orders = Fakes.OrderService(testDb.Context, Fakes.Notifications());
        var result = await orders.PlaceOrderAsync(user.Id, new PlaceOrderRequest { ShippingAddressId = address.Id }, "key-x");

        Assert.False(result.Succeeded);
        Assert.Equal(0, await testDb.Context.Orders.CountAsync());
    }

    [Fact]
    public async Task Empty_cart_cannot_be_ordered()
    {
        using var testDb = new TestDb();
        var user = testDb.AddUser();
        var address = testDb.AddAddress(user.Id);
        var orders = Fakes.OrderService(testDb.Context, Fakes.Notifications());

        var result = await orders.PlaceOrderAsync(user.Id, new PlaceOrderRequest { ShippingAddressId = address.Id }, null);

        Assert.False(result.Succeeded);
        Assert.Equal("Your cart is empty.", result.Errors[0]);
    }
}
