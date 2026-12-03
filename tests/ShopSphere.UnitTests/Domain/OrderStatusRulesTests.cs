using ShopSphere.Domain.Common;
using ShopSphere.Domain.Enums;

namespace ShopSphere.UnitTests.Domain;

// The order status flow from the PRD (Phase 4).
public class OrderStatusRulesTests
{
    [Theory]
    [InlineData(OrderStatus.Pending, OrderStatus.Confirmed)]
    [InlineData(OrderStatus.Pending, OrderStatus.Cancelled)]
    [InlineData(OrderStatus.Confirmed, OrderStatus.Processing)]
    [InlineData(OrderStatus.Processing, OrderStatus.Shipped)]
    [InlineData(OrderStatus.Shipped, OrderStatus.Delivered)]
    [InlineData(OrderStatus.Delivered, OrderStatus.ReturnRequested)]
    [InlineData(OrderStatus.Returned, OrderStatus.Refunded)]
    public void Allowed_changes_are_allowed(OrderStatus from, OrderStatus to)
    {
        Assert.True(OrderStatusRules.CanChange(from, to));
    }

    [Theory]
    [InlineData(OrderStatus.Pending, OrderStatus.Shipped)]       // cannot skip steps
    [InlineData(OrderStatus.Shipped, OrderStatus.Cancelled)]     // too late to cancel
    [InlineData(OrderStatus.Delivered, OrderStatus.Pending)]     // cannot go back
    [InlineData(OrderStatus.Cancelled, OrderStatus.Confirmed)]   // final status
    [InlineData(OrderStatus.Refunded, OrderStatus.Returned)]     // final status
    public void Other_changes_are_rejected(OrderStatus from, OrderStatus to)
    {
        Assert.False(OrderStatusRules.CanChange(from, to));
    }

    // Scenario 10 (unit part): who can cancel.
    [Theory]
    [InlineData(OrderStatus.Pending, true)]
    [InlineData(OrderStatus.Confirmed, true)]
    [InlineData(OrderStatus.Processing, false)]
    [InlineData(OrderStatus.Shipped, false)]
    public void Customer_can_cancel_only_before_processing(OrderStatus status, bool expected)
    {
        Assert.Equal(expected, OrderStatusRules.CustomerCanCancel(status));
    }
}
