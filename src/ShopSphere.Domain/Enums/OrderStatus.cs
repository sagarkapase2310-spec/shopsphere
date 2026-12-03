namespace ShopSphere.Domain.Enums;

// All the steps an order can be in. (See PRD Phase 4: order status flow.)
public enum OrderStatus
{
    Pending,
    Confirmed,
    Processing,
    Shipped,
    Delivered,
    Cancelled,
    PaymentFailed,
    ReturnRequested,
    Returned,
    Refunded
}
