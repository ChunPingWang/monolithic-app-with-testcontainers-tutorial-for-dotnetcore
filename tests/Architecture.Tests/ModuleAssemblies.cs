using System.Reflection;

namespace Architecture.Tests;

internal static class ModuleAssemblies
{
    public static readonly Assembly SharedKernelDomain = typeof(SharedKernel.Domain.Interfaces.IAggregateRoot).Assembly;
    public static readonly Assembly SharedKernelContracts = typeof(SharedKernel.Contracts.Events.OrderCreatedEvent).Assembly;

    public static readonly Assembly ProductDomain = typeof(Product.Domain.AssemblyMarker).Assembly;
    public static readonly Assembly ProductApplication = typeof(Product.Application.AssemblyMarker).Assembly;
    public static readonly Assembly ProductInfrastructure = typeof(Product.Infrastructure.AssemblyMarker).Assembly;
    public static readonly Assembly ProductModule = typeof(Product.Module.ProductModuleExtensions).Assembly;

    public static readonly Assembly PaymentDomain = typeof(Payment.Domain.AssemblyMarker).Assembly;
    public static readonly Assembly PaymentApplication = typeof(Payment.Application.AssemblyMarker).Assembly;
    public static readonly Assembly PaymentInfrastructure = typeof(Payment.Infrastructure.AssemblyMarker).Assembly;
    public static readonly Assembly PaymentModule = typeof(Payment.Module.PaymentModuleExtensions).Assembly;

    public static readonly Assembly InventoryDomain = typeof(Inventory.Domain.AssemblyMarker).Assembly;
    public static readonly Assembly InventoryApplication = typeof(Inventory.Application.AssemblyMarker).Assembly;
    public static readonly Assembly InventoryInfrastructure = typeof(Inventory.Infrastructure.AssemblyMarker).Assembly;
    public static readonly Assembly InventoryModule = typeof(Inventory.Module.InventoryModuleExtensions).Assembly;
}
