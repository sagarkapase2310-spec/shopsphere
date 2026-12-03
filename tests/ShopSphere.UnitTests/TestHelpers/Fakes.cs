using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using ShopSphere.Application.Interfaces;
using ShopSphere.Infrastructure.Persistence;
using ShopSphere.Infrastructure.Services;

namespace ShopSphere.UnitTests.TestHelpers;

// Builds the real services with fake (or in-memory) helpers around them.
public static class Fakes
{
    public static IDistributedCache Cache()
    {
        return new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions()));
    }

    public static InventoryService InventoryService(AppDbContext db)
    {
        return new InventoryService(db, Cache(), NullLogger<InventoryService>.Instance);
    }

    public static CartService CartService(AppDbContext db)
    {
        return new CartService(db);
    }

    // The notification service is a Moq "mock": it does nothing,
    // but it remembers every call, so a test can check "was an email queued?".
    public static Mock<INotificationService> Notifications()
    {
        return new Mock<INotificationService>();
    }

    public static OrderService OrderService(AppDbContext db, Mock<INotificationService> notifications)
    {
        return new OrderService(db, CartService(db), InventoryService(db), notifications.Object, NullLogger<OrderService>.Instance);
    }
}
