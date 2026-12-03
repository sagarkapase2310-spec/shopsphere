using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace ShopSphere.Application;

// All services of the Application layer are registered here.
// Program.cs calls: builder.Services.AddApplication();
public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        // Finds every FluentValidation validator in this project and registers it.
        // Then a controller can ask for IValidator<ProductRequest> in its constructor.
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);

        return services;
    }
}
