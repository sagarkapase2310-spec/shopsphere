using ShopSphere.Domain.Common;

namespace ShopSphere.Domain.Entities;

// A product category. It can have a parent (then it is a subcategory).
// Example: "Electronics" (parent) -> "Mobiles" (subcategory)
// We allow only 2 levels: category and subcategory.
public class Category : BaseEntity
{
    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    public bool IsActive { get; set; } = true;

    // null = top level category
    public int? ParentCategoryId { get; set; }

    public Category? ParentCategory { get; set; }

    public List<Category> SubCategories { get; set; } = new();

    public List<Product> Products { get; set; } = new();
}
