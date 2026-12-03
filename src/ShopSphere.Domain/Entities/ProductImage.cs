using ShopSphere.Domain.Common;

namespace ShopSphere.Domain.Entities;

public class ProductImage : BaseEntity
{
    public int ProductId { get; set; }

    public Product Product { get; set; } = null!;

    // Address of the image, for example "/uploads/products/abc.jpg"
    public string ImageUrl { get; set; } = string.Empty;

    // The main image is shown in the product list.
    public bool IsMain { get; set; }
}
