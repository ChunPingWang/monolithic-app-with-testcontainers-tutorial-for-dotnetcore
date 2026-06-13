using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Product.Infrastructure;

namespace Product.Module;

public static class ProductModuleExtensions
{
    public static IServiceCollection AddProductModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddValidatorsFromAssembly(Application.AssemblyMarker.Assembly);
        services.AddProductInfrastructure(configuration);
        return services;
    }
}
