using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Payment.Infrastructure;

namespace Payment.Module;

public static class PaymentModuleExtensions
{
    public static IServiceCollection AddPaymentModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddValidatorsFromAssembly(Application.AssemblyMarker.Assembly);
        services.AddPaymentInfrastructure(configuration);
        return services;
    }
}
