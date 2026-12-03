namespace ShopSphere.Contracts;

// All events go to ONE RabbitMQ exchange of type "topic".
// The "routing key" is the name of the event. Each service makes its own queue
// and says which routing keys it wants to receive (this is called a "binding").
//
//   Order service ──publish "order.placed"──► [exchange shopsphere.events] ──► catalog-service queue
//                                                                          └─► (any other queue bound to "order.placed")
public static class RoutingKeys
{
    public const string ExchangeName = "shopsphere.events";

    // ----- Identity service publishes -----
    public const string UserRegistered = "identity.user-registered";
    public const string PasswordResetRequested = "identity.password-reset-requested";

    // ----- Order service publishes -----
    public const string OrderPlaced = "order.placed";
    public const string OrderStatusChanged = "order.status-changed";
    public const string CartAbandoned = "order.cart-abandoned";

    // ----- Catalog service publishes -----
    public const string StockReserved = "catalog.stock-reserved";
    public const string StockReservationFailed = "catalog.stock-reservation-failed";
    public const string LowStock = "catalog.low-stock";

    // ----- Payment service publishes -----
    public const string CashOnDeliverySelected = "payment.cod-selected";
    public const string PaymentSucceeded = "payment.succeeded";
    public const string PaymentFailed = "payment.failed";
    public const string PaymentRefunded = "payment.refunded";
}
