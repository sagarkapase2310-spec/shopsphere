using ShopSphere.Application.Common;
using ShopSphere.Application.DTOs.Catalog;

namespace ShopSphere.Application.Interfaces;

public interface IProductService
{
    // includeInactive = false for customers (only active products), true for admins.
    Task<PagedResult<ProductListItemDto>> GetProductsAsync(ProductQuery query, bool includeInactive);

    Task<ProductDetailsDto?> GetByIdAsync(int id, bool includeInactive);

    Task<ServiceResult<ProductDetailsDto>> CreateAsync(ProductRequest request);

    Task<ServiceResult<ProductDetailsDto>> UpdateAsync(int id, ProductRequest request);

    // Soft delete
    Task<ServiceResult> DeleteAsync(int id);

    // ----- images -----
    Task<ServiceResult<ProductDetailsDto>> AddImageAsync(int productId, Stream fileStream, string fileName, long fileSize);

    Task<ServiceResult<ProductDetailsDto>> DeleteImageAsync(int productId, int imageId);

    Task<ServiceResult<ProductDetailsDto>> SetMainImageAsync(int productId, int imageId);
}
