using ShopSphere.Domain.Common;

namespace ShopSphere.Domain.Entities;

// One product line in the cart.
// We do NOT save the price here. The price is always read from the Product table,
// so the customer can never send a fake price.
public class CartItem : BaseEntity
{
    public int CartId { get; set; }

    public Cart Cart { get; set; } = null!;

    public int ProductId { get; set; }

    public Product Product { get; set; } = null!;

    public int Quantity { get; set; }
}
