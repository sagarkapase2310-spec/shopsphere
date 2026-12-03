using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using ShopSphere.Application.Common;
using ShopSphere.Application.DTOs.Catalog;
using ShopSphere.Application.Interfaces;
using ShopSphere.Domain.Entities;
using ShopSphere.Infrastructure.Persistence;

namespace ShopSphere.Infrastructure.Services;

public class CategoryService : ICategoryService
{
    // Cache key for the customer category list.
    public const string ActiveCategoriesCacheKey = "categories:active";

    private readonly AppDbContext _dbContext;
    private readonly IDistributedCache _cache;

    public CategoryService(AppDbContext dbContext, IDistributedCache cache)
    {
        _dbContext = dbContext;
        _cache = cache;
    }

    public async Task<List<CategoryDto>> GetAllAsync(bool includeInactive)
    {
        // 1. Customers: try the cache first.
        if (!includeInactive)
        {
            string? cachedJson = await _cache.GetStringAsync(ActiveCategoriesCacheKey);
            if (cachedJson != null)
            {
                return JsonSerializer.Deserialize<List<CategoryDto>>(cachedJson) ?? new List<CategoryDto>();
            }
        }

        // 2. Read all categories from the database (it is a small table).
        var categories = await _dbContext.Categories
            .AsNoTracking()               // read only, a bit faster
            .OrderBy(c => c.Name)
            .ToListAsync();

        if (!includeInactive)
        {
            categories = categories.Where(c => c.IsActive).ToList();
        }

        // 3. Build the tree: top-level categories with their subcategories inside.
        var result = categories
            .Where(c => c.ParentCategoryId == null)
            .Select(parent =>
            {
                var dto = ToDto(parent);
                dto.SubCategories = categories
                    .Where(child => child.ParentCategoryId == parent.Id)
                    .Select(ToDto)
                    .ToList();
                return dto;
            })
            .ToList();

        // 4. Customers: save in the cache for 30 minutes.
        if (!includeInactive)
        {
            await _cache.SetStringAsync(ActiveCategoriesCacheKey, JsonSerializer.Serialize(result),
                new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(30) });
        }

        return result;
    }

    public async Task<ServiceResult<CategoryDto>> CreateAsync(CategoryRequest request)
    {
        string? error = await CheckRulesAsync(request, currentId: null);
        if (error != null)
        {
            return ServiceResult<CategoryDto>.Failure(error);
        }

        var category = new Category
        {
            Name = request.Name.Trim(),
            Description = request.Description,
            IsActive = request.IsActive,
            ParentCategoryId = request.ParentCategoryId
        };

        _dbContext.Categories.Add(category);
        await _dbContext.SaveChangesAsync();

        await _cache.RemoveAsync(ActiveCategoriesCacheKey); // list changed -> clear cache
        await CatalogCache.BumpVersionAsync(_cache);

        return ServiceResult<CategoryDto>.Success(ToDto(category));
    }

    public async Task<ServiceResult<CategoryDto>> UpdateAsync(int id, CategoryRequest request)
    {
        var category = await _dbContext.Categories.FindAsync(id);
        if (category == null)
        {
            return ServiceResult<CategoryDto>.Failure("Category not found.");
        }

        string? error = await CheckRulesAsync(request, currentId: id);
        if (error != null)
        {
            return ServiceResult<CategoryDto>.Failure(error);
        }

        // A category that has subcategories cannot become a subcategory itself (only 2 levels).
        if (request.ParentCategoryId != null && await _dbContext.Categories.AnyAsync(c => c.ParentCategoryId == id))
        {
            return ServiceResult<CategoryDto>.Failure("This category has subcategories, so it cannot have a parent.");
        }

        category.Name = request.Name.Trim();
        category.Description = request.Description;
        category.IsActive = request.IsActive;
        category.ParentCategoryId = request.ParentCategoryId;

        await _dbContext.SaveChangesAsync();

        await _cache.RemoveAsync(ActiveCategoriesCacheKey);
        await CatalogCache.BumpVersionAsync(_cache); // product lists show the category name

        return ServiceResult<CategoryDto>.Success(ToDto(category));
    }

    // Business rules that need the database. Returns an error message, or null if all is OK.
    private async Task<string?> CheckRulesAsync(CategoryRequest request, int? currentId)
    {
        string name = request.Name.Trim();

        bool nameTaken = await _dbContext.Categories
            .AnyAsync(c => c.Name == name && c.Id != currentId);
        if (nameTaken)
        {
            return $"A category named '{name}' already exists.";
        }

        if (request.ParentCategoryId != null)
        {
            if (request.ParentCategoryId == currentId)
            {
                return "A category cannot be its own parent.";
            }

            var parent = await _dbContext.Categories.FindAsync(request.ParentCategoryId);
            if (parent == null)
            {
                return "Parent category not found.";
            }

            // Only 2 levels: the parent must be a top-level category.
            if (parent.ParentCategoryId != null)
            {
                return "A subcategory cannot have its own subcategories.";
            }
        }

        return null;
    }

    private static CategoryDto ToDto(Category category)
    {
        return new CategoryDto
        {
            Id = category.Id,
            Name = category.Name,
            Description = category.Description,
            IsActive = category.IsActive,
            ParentCategoryId = category.ParentCategoryId
        };
    }
}
