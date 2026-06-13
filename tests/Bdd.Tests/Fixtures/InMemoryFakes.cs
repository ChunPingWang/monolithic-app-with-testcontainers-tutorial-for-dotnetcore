using System.Collections.Concurrent;
using System.Text.Json;
using Inventory.Domain.Model;
using Inventory.Domain.Ports.Outbound;
using MediatR;
using Payment.Domain.Model;
using Payment.Domain.Ports.Outbound;
using Product.Domain.Model;
using Product.Domain.Ports.Outbound;
using SharedKernel.Contracts.Events;
using SharedKernel.Domain.Interfaces;
using SharedKernel.Domain.Ports;

namespace Bdd.Tests.Fixtures;

internal sealed class InMemoryOutbox : IOutbox, IOutboxDispatcher
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);
    private readonly ConcurrentQueue<(string Type, string Payload)> _rows = new();
    private readonly IPublisher _publisher;
    public InMemoryOutbox(IPublisher publisher) { _publisher = publisher; }
    public void Enqueue(string eventType, string payload) => _rows.Enqueue((eventType, payload));
    public async Task DispatchPendingAsync(CancellationToken ct = default)
    {
        while (_rows.TryDequeue(out var r))
        {
            IntegrationEvent? n = r.Type switch
            {
                nameof(OrderCreatedEvent) => JsonSerializer.Deserialize<OrderCreatedEvent>(r.Payload, JsonOpts),
                nameof(PaymentCompletedEvent) => JsonSerializer.Deserialize<PaymentCompletedEvent>(r.Payload, JsonOpts),
                nameof(PaymentFailedEvent) => JsonSerializer.Deserialize<PaymentFailedEvent>(r.Payload, JsonOpts),
                _ => null,
            };
            if (n is not null) await _publisher.Publish(n, ct);
        }
    }
}

internal sealed class InMemoryProductRepository : IProductWriteRepository
{
    private readonly ConcurrentDictionary<ProductId, Product.Domain.Model.Product> _store = new();
    public Task<Product.Domain.Model.Product?> GetAsync(ProductId id, CancellationToken ct = default) =>
        Task.FromResult(_store.TryGetValue(id, out var v) ? v : null);
    public Task<Product.Domain.Model.Product?> GetBySkuAsync(string sku, CancellationToken ct = default) =>
        Task.FromResult(_store.Values.FirstOrDefault(p => p.Sku == sku));
    public Task AddAsync(Product.Domain.Model.Product p, CancellationToken ct = default) { _store[p.Id] = p; return Task.CompletedTask; }
    public Task SaveChangesAsync(CancellationToken ct = default) => Task.CompletedTask;
}

internal sealed class InMemoryOrderRepository : IOrderWriteRepository
{
    private readonly ConcurrentDictionary<OrderId, Order> _store = new();
    private DomainEventCollector? _collector;
    private IOutbox? _outbox;

    public void WireDomainEventDispatch(DomainEventCollector c, IOutbox o) { _collector = c; _outbox = o; }

    public Task<Order?> GetAsync(OrderId id, CancellationToken ct = default) =>
        Task.FromResult(_store.TryGetValue(id, out var v) ? v : null);
    public Task AddAsync(Order o, CancellationToken ct = default) { _store[o.Id] = o; return Task.CompletedTask; }
    public Task SaveChangesAsync(CancellationToken ct = default)
    {
        if (_collector is not null && _outbox is not null)
            _collector.Collect(_store.Values, _outbox);
        return Task.CompletedTask;
    }
    public IReadOnlyList<Order> Snapshot() => _store.Values.ToList();
}

internal sealed class InMemoryPaymentRepository : IPaymentWriteRepository
{
    private readonly ConcurrentDictionary<Payment.Domain.Model.PaymentId, Payment.Domain.Model.Payment> _byId = new();
    private readonly ConcurrentDictionary<string, Payment.Domain.Model.PaymentId> _byKey = new();
    public Task<Payment.Domain.Model.Payment?> GetAsync(Payment.Domain.Model.PaymentId id, CancellationToken ct = default) =>
        Task.FromResult(_byId.TryGetValue(id, out var v) ? v : null);
    public Task<Payment.Domain.Model.Payment?> GetByIdempotencyKeyAsync(string key, CancellationToken ct = default) =>
        Task.FromResult(_byKey.TryGetValue(key, out var id) && _byId.TryGetValue(id, out var p) ? p : null);
    public Task AddAsync(Payment.Domain.Model.Payment p, CancellationToken ct = default)
    {
        _byId[p.Id] = p; _byKey[p.IdempotencyKey] = p.Id; return Task.CompletedTask;
    }
    public Task SaveChangesAsync(CancellationToken ct = default) => Task.CompletedTask;
    public IReadOnlyList<Payment.Domain.Model.Payment> Snapshot() => _byId.Values.ToList();
}

internal sealed class InMemoryStockRepository : IStockWriteRepository
{
    private readonly ConcurrentDictionary<ProductRef, Stock> _store = new();
    public Task<Stock?> GetByProductAsync(ProductRef p, CancellationToken ct = default) =>
        Task.FromResult(_store.TryGetValue(p, out var v) ? v : null);
    public Task AddAsync(Stock s, CancellationToken ct = default) { _store[s.ProductId] = s; return Task.CompletedTask; }
    public Task SaveChangesAsync(CancellationToken ct = default) => Task.CompletedTask;
    public IReadOnlyDictionary<ProductRef, Stock> Snapshot() => _store;
}

internal sealed class InMemoryCacheAdapter : ICachePort
{
    private readonly ConcurrentDictionary<string, string> _store = new();
    public Task<T?> GetAsync<T>(string key, CancellationToken ct = default) where T : class =>
        _store.TryGetValue(key, out var raw) ? Task.FromResult(JsonSerializer.Deserialize<T>(raw)) : Task.FromResult<T?>(null);
    public Task SetAsync<T>(string key, T v, TimeSpan? exp = null, CancellationToken ct = default) where T : class
    { _store[key] = JsonSerializer.Serialize(v); return Task.CompletedTask; }
    public Task RemoveAsync(string key, CancellationToken ct = default) { _store.TryRemove(key, out _); return Task.CompletedTask; }
}

internal sealed class InMemorySearchAdapter : ISearchPort
{
    public Task IndexProductAsync(ProductSearchHit hit, CancellationToken ct = default) => Task.CompletedTask;
    public Task RemoveProductAsync(Guid productId, CancellationToken ct = default) => Task.CompletedTask;
    public Task<PagedResult<ProductSearchHit>> SearchAsync(ProductSearchQuery q, CancellationToken ct = default) =>
        Task.FromResult(new PagedResult<ProductSearchHit>([], 0, q.Page, q.PageSize));
}

internal sealed class InMemoryStorageAdapter : IObjectStorage
{
    public Task EnsureBucketAsync(string bucket, CancellationToken ct = default) => Task.CompletedTask;
    public Task UploadAsync(string bucket, string key, Stream content, string contentType, CancellationToken ct = default) => Task.CompletedTask;
    public Task<Stream> DownloadAsync(string bucket, string key, CancellationToken ct = default) =>
        Task.FromResult<Stream>(new MemoryStream());
    public Task<string> GetPresignedUrlAsync(string bucket, string key, TimeSpan exp, CancellationToken ct = default) =>
        Task.FromResult($"http://fake/{bucket}/{key}");
}

internal sealed class StubSecretProvider : ISecretProvider
{
    public Task<string> GetSecretAsync(string path, CancellationToken ct = default) => Task.FromResult("bdd-secret");
    public Task<IReadOnlyDictionary<string, string>> GetSecretsAsync(string path, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyDictionary<string, string>>(new Dictionary<string, string> { ["value"] = "bdd-secret" });
}
