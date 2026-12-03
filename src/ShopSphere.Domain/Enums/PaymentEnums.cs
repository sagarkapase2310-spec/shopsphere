namespace ShopSphere.Domain.Enums;

public enum PaymentMethod
{
    CashOnDelivery,
    Online
}

public enum PaymentStatus
{
    Pending,    // waiting for the customer / gateway
    Succeeded,  // money received
    Failed,     // payment did not work
    Refunded    // money given back
}
