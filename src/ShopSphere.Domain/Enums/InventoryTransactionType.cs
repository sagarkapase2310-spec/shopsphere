namespace ShopSphere.Domain.Enums;

// Why the stock changed.
public enum InventoryTransactionType
{
    InitialStock,      // stock given when the product was created
    OrderPlaced,       // customer ordered -> stock goes down (reserved for the order)
    OrderReleased,     // order cancelled / payment failed / payment time over -> stock goes back up
    AdminAdjustment    // admin added or removed stock by hand (restock, damaged, count fix...)
}
