namespace ShopSphere.Ordering;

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

// See Order.StockStatus
public enum StockStatus
{
    Waiting,
    Reserved,
    Failed
}
