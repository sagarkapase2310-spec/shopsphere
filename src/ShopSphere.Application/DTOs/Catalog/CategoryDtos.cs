namespace ShopSphere.Application.DTOs.Catalog;

// Sent to the React app.
public class CategoryDto
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    public bool IsActive { get; set; }

    public int? ParentCategoryId { get; set; }

    public List<CategoryDto> SubCategories { get; set; } = new();
}

// Used for both "create" and "update". Rules are in CategoryRequestValidator.
public class CategoryRequest
{
    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    public bool IsActive { get; set; } = true;

    public int? ParentCategoryId { get; set; }
}
