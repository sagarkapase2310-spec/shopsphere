using Microsoft.Extensions.Caching.Distributed;

namespace ShopSphere.Infrastructure.Services;

// Helper for caching PRODUCT LISTS.
//
// Problem: there are thousands of possible list URLs (search words, filters, pages...).
// When one product changes, we cannot find and delete all those cache entries.
//
// Simple solution: a "version" number.
//   - Every list cache key contains the current version:  products:list:v638...:search=phone&page=1
//   - When ANY product, category or stock changes, we set a NEW version.
//   - New requests use new keys, so they never read old data.
//   - The old entries are never read again and simply expire (after 60 seconds).
public static class CatalogCache
{
    private const string VersionKey = "catalog:version";

    public static async Task<string> GetVersionAsync(IDistributedCache cache)
    {
        string? version = await cache.GetStringAsync(VersionKey);

        if (version == null)
        {
            version = DateTime.UtcNow.Ticks.ToString();
            await cache.SetStringAsync(VersionKey, version);
        }

        return version;
    }

    // Call this after any change that can change a product list.
    public static async Task BumpVersionAsync(IDistributedCache cache)
    {
        await cache.SetStringAsync(VersionKey, DateTime.UtcNow.Ticks.ToString());
    }
}
