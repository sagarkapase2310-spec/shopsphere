using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using ShopSphere.Application.DTOs.Cart;
using ShopSphere.Application.DTOs.Orders;
using ShopSphere.Application.DTOs.Payments;
using ShopSphere.Application.Interfaces;
using ShopSphere.Domain.Enums;
using ShopSphere.Infrastructure.Services;
using ShopSphere.Infrastructure.Settings;
using ShopSphere.UnitTests.TestHelpers;

namespace ShopSphere.UnitTests.Services;

// Scenario 8: payment failure. Plus: signature check and payment success.
public class PaymentServiceTests
{
    private const string WebhookSecret = "unit-test-secret";

    private class Setup
    {
        public TestDb TestDb = null!;
        public Mock<INotificationService> Notifications = null!;
        public PaymentService Payments = null!;
        public int UserId;
        public int OrderId;
        public string GatewayOrderId = "";
        public decimal Amount;
    }

    // A customer with a Pending order and a started online payment.
    private static async Task<Setup> CreateAsync()
    {
        var testDb = new TestDb();
        var user = testDb.AddUser();
        var address = testDb.AddAddress(user.Id);
        var product = testDb.AddProduct(testDb.AddCategory(), price: 1500, stock: 10);
        var notifications = Fakes.Notifications();

        await Fakes.CartService(testDb.Context).AddItemAsync(user.Id, new AddCartItemRequest { ProductId = product.Id, Quantity = 1 });
        var order = (await Fakes.OrderService(testDb.Context, notifications)
            .PlaceOrderAsync(user.Id, new PlaceOrderRequest { ShippingAddressId = address.Id }, "k1")).Data!;

        var gateway = new TestPaymentGateway();
        var payments = new PaymentService(
            testDb.Context,
            gateway,
            gateway,
            Options.Create(new PaymentSettings { WebhookSecret = WebhookSecret }),
            notifications.Object,
            NullLogger<PaymentService>.Instance);

        var payment = (await payments.InitiateAsync(user.Id, new InitiatePaymentRequest { OrderId = order.Id, Method = "Online" })).Data!;

        return new Setup
        {
            TestDb = testDb,
            Notifications = notifications,
            Payments = payments,
            UserId = user.Id,
            OrderId = order.Id,
            GatewayOrderId = payment.GatewayOrderId!,
            Amount = payment.Amount
        };
    }

    // Builds a webhook body and signs it like the gateway does.
    private static (string body, string signature) Webhook(string eventId, string eventType, string gatewayOrderId, decimal amount)
    {
        string body = JsonSerializer.Serialize(new PaymentWebhookPayload
        {
            EventId = eventId,
            EventType = eventType,
            GatewayOrderId = gatewayOrderId,
            GatewayPaymentId = "pay_test",
            Amount = amount,
            FailureReason = eventType == "payment.failed" ? "Card declined" : null
        });

        byte[] hash = HMACSHA256.HashData(Encoding.UTF8.GetBytes(WebhookSecret), Encoding.UTF8.GetBytes(body));
        return (body, Convert.ToHexString(hash).ToLowerInvariant());
    }

    private static async Task<string> OrderStatus(Setup s)
    {
        var order = await s.TestDb.Context.Orders.FindAsync(s.OrderId);
        await s.TestDb.Context.Entry(order!).ReloadAsync();
        return order!.Status.ToString();
    }

    [Fact]
    public async Task Failed_payment_marks_the_payment_failed_and_keeps_the_order_pending()
    {
        var s = await CreateAsync();
        using (s.TestDb)
        {
            var (body, signature) = Webhook("evt_1", "payment.failed", s.GatewayOrderId, s.Amount);

            var result = await s.Payments.ProcessWebhookAsync(body, signature);

            Assert.True(result.Succeeded);
            var payments = await s.Payments.GetOrderPaymentsAsync(s.OrderId, s.UserId, isStaff: false);
            Assert.Equal("Failed", payments![0].Status);
            Assert.Equal("Card declined", payments[0].FailureReason);

            // The customer can try again, so the order stays Pending. No "confirmed" email.
            Assert.Equal("Pending", await OrderStatus(s));
            s.Notifications.Verify(n => n.QueueOrderEmailAsync(s.OrderId, NotificationType.OrderConfirmed), Times.Never);
        }
    }

    [Fact]
    public async Task Successful_payment_confirms_the_order_and_queues_one_email()
    {
        var s = await CreateAsync();
        using (s.TestDb)
        {
            var (body, signature) = Webhook("evt_2", "payment.captured", s.GatewayOrderId, s.Amount);

            await s.Payments.ProcessWebhookAsync(body, signature);

            Assert.Equal("Confirmed", await OrderStatus(s));
            s.Notifications.Verify(n => n.QueueOrderEmailAsync(s.OrderId, NotificationType.OrderConfirmed), Times.Once);
        }
    }

    [Fact]
    public async Task Webhook_with_a_wrong_signature_is_rejected()
    {
        var s = await CreateAsync();
        using (s.TestDb)
        {
            var (body, _) = Webhook("evt_3", "payment.captured", s.GatewayOrderId, s.Amount);

            var result = await s.Payments.ProcessWebhookAsync(body, "0000wrongsignature");

            Assert.False(result.Succeeded);
            Assert.Equal("Pending", await OrderStatus(s));
        }
    }

    [Fact]
    public async Task Wrong_amount_does_not_confirm_the_order()
    {
        var s = await CreateAsync();
        using (s.TestDb)
        {
            var (body, signature) = Webhook("evt_4", "payment.captured", s.GatewayOrderId, 1m);

            await s.Payments.ProcessWebhookAsync(body, signature);

            Assert.Equal("Pending", await OrderStatus(s));
            var payments = await s.Payments.GetOrderPaymentsAsync(s.OrderId, s.UserId, isStaff: false);
            Assert.Equal("Failed", payments![0].Status);
            Assert.Contains("Amount mismatch", payments[0].FailureReason);
        }
    }
}
