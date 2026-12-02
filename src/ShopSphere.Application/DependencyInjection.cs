using Microsoft.Extensions.DependencyInjection;

namespace ShopSphere.Application;

// All services of the Application layer are registered here.
// Program.cs calls: builder.Services.AddApplication();
public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        // Nothing to register yet.
        // In Phase 1 we will add MediatR and FluentValidation here.

        return services;
    }
}
