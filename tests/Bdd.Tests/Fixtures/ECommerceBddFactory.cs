using Inventory.Domain.Ports.Outbound;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Payment.Domain.Ports.Outbound;
using Product.Domain.Ports.Outbound;
using SharedKernel.Contracts.Events;
using SharedKernel.Domain.Interfaces;
using SharedKernel.Domain.Ports;

namespace Bdd.Tests.Fixtures;

public sealed class ECommerceBddFactory : WebApplicationFactory<Program>
{
    internal InMemoryProductRepository Products { get; } = new();
    internal InMemoryOrderRepository Orders { get; } = new();
    internal InMemoryPaymentRepository Payments { get; } = new();
    internal InMemoryStockRepository Stocks { get; } = new();

    private readonly InMemoryCacheAdapter _cache = new();
    private readonly InMemorySearchAdapter _search = new();
    private readonly InMemoryStorageAdapter _storage = new();
    private readonly StubSecretProvider _secrets = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Bdd");
        builder.UseSetting("Keycloak:UseStub", "true");
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IProductWriteRepository>();
            services.RemoveAll<IOrderWriteRepository>();
            services.RemoveAll<ICachePort>();
            services.RemoveAll<ISearchPort>();
            services.RemoveAll<IPaymentWriteRepository>();
            services.RemoveAll<IStockWriteRepository>();
            services.RemoveAll<IDistributedLock>();
            services.RemoveAll<IObjectStorage>();
            services.RemoveAll<ISecretProvider>();
            services.RemoveAll<IPaymentGateway>();
            services.RemoveAll<IOutbox>();
            services.RemoveAll<IOutboxDispatcher>();

            services.AddSingleton<IProductWriteRepository>(Products);
            services.AddSingleton<IOrderWriteRepository>(Orders);
            services.AddSingleton<IPaymentWriteRepository>(Payments);
            services.AddSingleton<IStockWriteRepository>(Stocks);
            services.AddSingleton<ICachePort>(_cache);
            services.AddSingleton<ISearchPort>(_search);
            services.AddSingleton<IObjectStorage>(_storage);
            services.AddSingleton<ISecretProvider>(_secrets);
            services.AddSingleton<IDistributedLock, Inventory.Infrastructure.Lock.SemaphoreLockAdapter>();
            services.AddSingleton<IPaymentGateway, Payment.Infrastructure.Gateway.StubPaymentGateway>();
            services.AddSingleton<Inventory.Domain.Services.StockAllocationService>();
            services.AddSingleton<InMemoryOutbox>();
            services.AddSingleton<IOutbox>(sp => sp.GetRequiredService<InMemoryOutbox>());
            services.AddSingleton<IOutboxDispatcher>(sp => sp.GetRequiredService<InMemoryOutbox>());
        });
    }

    protected override IHost CreateHost(IHostBuilder builder)
    {
        var host = base.CreateHost(builder);
        using var scope = host.Services.CreateScope();
        Orders.WireDomainEventDispatch(
            scope.ServiceProvider.GetRequiredService<DomainEventCollector>(),
            scope.ServiceProvider.GetRequiredService<IOutbox>());
        return host;
    }
}
