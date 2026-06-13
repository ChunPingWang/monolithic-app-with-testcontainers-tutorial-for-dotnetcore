using Inventory.Domain.Ports.Outbound;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Payment.Domain.Ports.Outbound;
using Product.Domain.Ports.Outbound;
using Microsoft.Extensions.Hosting;
using SharedKernel.Contracts.Events;
using SharedKernel.Domain.Interfaces;
using SharedKernel.Domain.Ports;
using TestInfrastructure.Fakes.Inventory;
using TestInfrastructure.Fakes.Payments;
using TestInfrastructure.Fakes.Products;
using TestInfrastructure.Fakes.SharedKernel;

namespace EndToEnd.Tests.Fixtures;

/// "Testing-Lite": replaces every Outbound Port with an in-memory fake so the full
/// MediatR event chain (Order → Payment → Inventory → Complete) can be exercised
/// without any external containers.
public sealed class ECommerceWebFactory : WebApplicationFactory<Program>
{
    public InMemoryProductRepository Products { get; } = new();
    public InMemoryOrderRepository Orders { get; } = new();
    public InMemoryPaymentRepository Payments { get; } = new();
    public InMemoryStockRepository Stocks { get; } = new();
    public InMemoryCacheAdapter Cache { get; } = new();
    public InMemorySearchAdapter Search { get; } = new();
    public InMemoryStorageAdapter Storage { get; } = new();
    public ConfigSecretProvider Secrets { get; } = new ConfigSecretProvider()
        .Add("payment-gateway/api-key", new Dictionary<string, string> { ["value"] = "test-key" });

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        // UseSetting fires early enough to be observed by AddKeycloakAuth(builder.Configuration),
        // unlike ConfigureAppConfiguration which runs after the WebApplicationBuilder
        // has already wired up authentication.
        builder.UseSetting("Keycloak:UseStub", "true");
        builder.ConfigureTestServices(services =>
        {
            // Wipe any module-time registrations of the outbound ports
            services.RemoveAll<IProductWriteRepository>();
            services.RemoveAll<IOrderWriteRepository>();
            services.RemoveAll<ISearchPort>();
            services.RemoveAll<ICachePort>();
            services.RemoveAll<IPaymentWriteRepository>();
            services.RemoveAll<IStockWriteRepository>();
            services.RemoveAll<IDistributedLock>();
            services.RemoveAll<IObjectStorage>();
            services.RemoveAll<ISecretProvider>();
            services.RemoveAll<IPaymentGateway>();
            services.RemoveAll<IOutbox>();
            services.RemoveAll<IOutboxDispatcher>();

            // Inject in-memory fakes
            services.AddSingleton<IProductWriteRepository>(Products);
            services.AddSingleton<IOrderWriteRepository>(Orders);
            services.AddSingleton<IPaymentWriteRepository>(Payments);
            services.AddSingleton<IStockWriteRepository>(Stocks);
            services.AddSingleton<ICachePort>(Cache);
            services.AddSingleton<ISearchPort>(Search);
            services.AddSingleton<IObjectStorage>(Storage);
            services.AddSingleton<ISecretProvider>(Secrets);
            services.AddSingleton<IDistributedLock, Inventory.Infrastructure.Lock.SemaphoreLockAdapter>();
            services.AddSingleton<IPaymentGateway, Payment.Infrastructure.Gateway.StubPaymentGateway>();
            services.AddSingleton<Inventory.Domain.Services.StockAllocationService>();

            // Outbox: one InMemory instance serves both producer and consumer for tests
            services.AddSingleton<InMemoryOutbox>();
            services.AddSingleton<IOutbox>(sp => sp.GetRequiredService<InMemoryOutbox>());
            services.AddSingleton<IOutboxDispatcher>(sp => sp.GetRequiredService<InMemoryOutbox>());
        });
    }

    /// After the host is built, wire the InMemory order repo into the real
    /// DomainEventCollector + IOutbox pair so its SaveChangesAsync exercises the
    /// same outbox flow the EF SaveChangesInterceptor would in production.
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
