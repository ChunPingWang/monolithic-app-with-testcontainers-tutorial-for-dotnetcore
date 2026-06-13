using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Minio;
using Payment.Domain.Ports.Outbound;
using Payment.Infrastructure.Gateway;
using Payment.Infrastructure.Persistence;
using Payment.Infrastructure.Secrets;
using SharedKernel.Domain.Interfaces;
using SharedKernel.Domain.Ports;

namespace Payment.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddPaymentInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection");
        if (!string.IsNullOrWhiteSpace(connectionString))
        {
            services.AddDbContext<PaymentDbContext>(o =>
                o.UseNpgsql(connectionString, npg => npg.MigrationsHistoryTable(
                    "__EFMigrationsHistory", PaymentDbContext.SchemaName)));

            services.AddScoped<IPaymentWriteRepository, EfPaymentRepository>();

            // Outbox plumbing
            services.AddScoped<IOutbox, PaymentOutbox>();
            services.AddScoped<IOutboxDispatcher, PaymentOutboxDispatcher>();
            services.AddHostedService<OutboxProcessor>();
        }

        // Vault
        var vaultAddress = configuration.GetValue<string>("Vault:Address");
        var vaultToken = configuration.GetValue<string>("Vault:Token");
        if (!string.IsNullOrWhiteSpace(vaultAddress) && !string.IsNullOrWhiteSpace(vaultToken))
        {
            services.AddSingleton<ISecretProvider>(
                _ => new VaultSecretProvider(vaultAddress, vaultToken));
        }

        // MinIO (receipts) — reuse the same client shape as Product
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
        }

        services.AddSingleton<IPaymentGateway, StubPaymentGateway>();

        return services;
    }
}
