using ShopSphere.Application.Common;
using ShopSphere.Application.DTOs.Catalog;

namespace ShopSphere.Application.Interfaces;

public interface ICategoryService
{
    // Returns top-level categories, each with its subcategories inside.
    // includeInactive = true only for admins.
    Task<List<CategoryDto>> GetAllAsync(bool includeInactive);

    Task<ServiceResult<CategoryDto>> CreateAsync(CategoryRequest request);

    Task<ServiceResult<CategoryDto>> UpdateAsync(int id, CategoryRequest request);
}
