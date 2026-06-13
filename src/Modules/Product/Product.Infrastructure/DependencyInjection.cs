using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Minio;
using Nest;
using Product.Domain.Ports.Outbound;
using Product.Infrastructure.Cache;
using Product.Infrastructure.Persistence;
using Product.Infrastructure.Search;
using Product.Infrastructure.Storage;
using SharedKernel.Contracts.Events;
using SharedKernel.Domain.Interfaces;
using SharedKernel.Domain.Ports;
using StackExchange.Redis;

namespace Product.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddProductInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // ── PostgreSQL ── (only when connection string is provided)
        var connectionString = configuration.GetConnectionString("DefaultConnection");
        if (!string.IsNullOrWhiteSpace(connectionString))
        {
            services.AddScoped<ProductOutbox>();
            services.AddScoped<DomainEventDispatchInterceptor>();
            services.AddDbContext<ProductDbContext>((sp, o) =>
            {
                o.UseNpgsql(connectionString, npg => npg.MigrationsHistoryTable(
                    "__EFMigrationsHistory", ProductDbContext.SchemaName));
                o.AddInterceptors(sp.GetRequiredService<DomainEventDispatchInterceptor>());
            });

            services.AddScoped<IOrderWriteRepository, EfOrderRepository>();
            services.AddScoped<IProductWriteRepository, EfProductRepository>();
            services.AddScoped<IOutbox>(sp => sp.GetRequiredService<ProductOutbox>());
            services.AddScoped<IOutboxDispatcher, ProductOutboxDispatcher>();
        }

        // Domain event plumbing (always registered — the in-memory test path needs them too)
        services.AddScoped<DomainEventCollector>();
        services.AddScoped<IDomainEventMapper, Product.Application.EventMappers.OrderDomainEventMapper>();

        // ── Redis ──
        var redisCfg = configuration.GetValue<string>("Redis:Configuration");
        if (!string.IsNullOrWhiteSpace(redisCfg))
        {
            services.AddSingleton<IConnectionMultiplexer>(
                _ => ConnectionMultiplexer.Connect(redisCfg));
            services.AddSingleton<ICachePort, RedisCacheAdapter>();
        }

        // ── Elasticsearch ──
        var esUri = configuration.GetValue<string>("Elasticsearch:Uri");
        if (!string.IsNullOrWhiteSpace(esUri))
        {
            var settings = new ConnectionSettings(new Uri(esUri))
                .DefaultIndex("products");
            services.AddSingleton<IElasticClient>(_ => new ElasticClient(settings));
            services.AddSingleton<ISearchPort, ElasticSearchAdapter>();
        }

        // ── MinIO ──
        var minioEndpoint = configuration.GetValue<string>("Minio:Endpoint");
        if (!string.IsNullOrWhiteSpace(minioEndpoint))
        {
            services.AddSingleton<IMinioClient>(_ =>
            {
                var client = new MinioClient()
                    .WithEndpoint(minioEndpoint)
                    .WithCredentials(
                        configuration.GetValue<string>("Minio:AccessKey")!,
                        configuration.GetValue<string>("Minio:SecretKey")!);
                if (configuration.GetValue<bool>("Minio:UseSsl"))
                    client = client.WithSSL();
                return client.Build();
            });
            services.AddSingleton<IObjectStorage, MinioStorageAdapter>();
        }

        return services;
    }
}
