# Testcontainers 電商模組化單體應用教程（.NET Core 版）

## ASP.NET Core 9 + MediatR INotification

---

## 一、架構轉型：微服務 → 模組化單體

### 1.1 什麼改變了

```
微服務版                              模組化單體版
─────────                            ──────────────
3 個獨立部署單元                      1 個部署單元，3 個邏輯模組
MassTransit + Kafka 跨服務事件流       MediatR INotification 進程內事件
每服務各自一個 DB                     共用 DB，Schema 隔離
Keycloak JWT 驗證每個服務             單一入口驗證
各服務獨立啟動 / 獨立掛               同生共死
```

### 1.2 什麼沒變

```
DDD Domain Model                     ✅ 保持不變
CQRS (Command / Query 分離)          ✅ 保持不變
Hexagonal Architecture               ✅ 保持不變
Outbound Port / Adapter 可切換        ✅ 保持不變
SOLID 原則                           ✅ 保持不變
Testcontainers 驗證真實基礎設施       ✅ 保持不變
```

### 1.3 容器精簡對照

| 元件             | 微服務版       | 單體版         | 原因                               |
|------------------|---------------|---------------|-------------------------------------|
| PostgreSQL       | × 3 (各服務)  | × 1 (Schema隔離)| 同一進程，共用連線池                 |
| Kafka            | ✅            | ❌ 移除        | 改用 MediatR INotification           |
| GCP Pub/Sub      | ✅            | ❌ 移除        | 外部通知降級為進程內事件              |
| Redis            | ✅            | ✅             | 快取 + 分散式鎖（部署多實例時仍需要）  |
| Elasticsearch    | ✅            | ✅             | 商品全文檢索                         |
| Keycloak         | ✅            | ✅             | 認證授權                             |
| MinIO            | ✅            | ✅             | 商品圖片 + 支付憑證                   |
| Vault            | ✅            | ✅             | 密鑰管理                             |

**Testcontainers 從 8 個減為 6 個（移除 Kafka + GCP Pub/Sub Emulator）**

---

### 1.4 架構圖

```
┌─────────────────────────────────────────────────────────────────┐
│                    單體應用 (Single Deployable)                   │
│                                                                   │
│  ┌─────────────┐                  ┌─────────────┐                │
│  │  商品模組    │  OrderCreated    │  支付模組    │                │
│  │  Product     │ ───────────→    │  Payment     │                │
│  │             │  Notification    │             │                │
│  │  Domain     │  InventoryDe-    │  Domain     │                │
│  │  App        │ ←───────────     │  App        │                │
│  │  Adapter    │  ductedEvent     │  Adapter    │                │
│  └──────┬──────┘                  └──────┬──────┘                │
│         │          PaymentCom-           │                        │
│         │         pletedEvent           │                        │
│         │              │                │                        │
│         │    ┌─────────▼─────────┐      │                        │
│         │    │   庫存模組        │      │                        │
│         │    │   Inventory       │      │                        │
│         │    │                   │      │                        │
│         │    │   Domain          │      │                        │
│         │    │   App             │      │                        │
│         │    │   Adapter         │      │                        │
│         │    └─────────┬─────────┘      │                        │
│         │              │                │                        │
│  ┌──────▼──────────────▼────────────────▼──────┐                │
│  │              共用基礎設施                     │                │
│  │  Keycloak Auth │ Vault Secrets │ Config     │                │
│  └────────────────────────────────────────────┘                │
│                                                                   │
│         Event Bus: MediatR IPublisher / INotification             │
└────────┬──────────┬──────────┬──────────┬──────────┬─────────────┘
         │          │          │          │          │
    PostgreSQL    Redis   Elasticsearch  MinIO     Vault
    (3 Schema)
```

### 1.5 模組間通訊規則

```
✅ 允許：透過 MediatR IPublisher.Publish() 發送 INotification
✅ 允許：透過 Shared Kernel 的 Value Object 傳遞資料
❌ 禁止：模組 A 直接引用模組 B 的 Domain Model
❌ 禁止：模組 A 直接存取模組 B 的 DbContext / Schema
❌ 禁止：跨模組 DB Transaction（為未來拆分保留彈性）
```

---

## 二、技術棧

| 類別             | 技術選型                                                |
|------------------|---------------------------------------------------------|
| Language         | C# 13 / .NET 9                                         |
| Framework        | ASP.NET Core 9 (Minimal API)                            |
| Build            | dotnet CLI, Directory.Build.props 統一版本               |
| Event Bus        | MediatR INotification + IPublisher                      |
| CQRS             | MediatR IRequest<T> (Command / Query)                   |
| ORM              | EF Core 9                                               |
| DB Migration     | EF Core Migrations (per DbContext, per Schema)          |
| Test             | xUnit, Testcontainers for .NET, FluentAssertions        |
| Mock             | NSubstitute                                             |
| Architecture     | NetArchTest.Rules                                       |
| BDD              | Reqnroll                                                |

### NuGet 套件清單

```xml
<!-- Core -->
MediatR                                 <!-- CQRS + Event Bus -->
FluentValidation.DependencyInjectionExtensions  <!-- Command 驗證 -->

<!-- Testcontainers -->
Testcontainers
Testcontainers.PostgreSql
Testcontainers.Redis
Testcontainers.Elasticsearch

<!-- 無預建模組 → GenericContainerBuilder -->
<!-- Keycloak, MinIO, Vault -->

<!-- Test -->
xunit
FluentAssertions
NSubstitute
NetArchTest.Rules
Reqnroll
Microsoft.AspNetCore.Mvc.Testing        <!-- WebApplicationFactory -->
```

---

## 三、交易邊界設計

### 策略：每模組獨立交易 + 最終一致性

```
[商品模組]                    [支付模組]                  [庫存模組]
    │                            │                          │
    │ TX-1: 建立訂單              │                          │
    │ SaveChangesAsync()         │                          │
    │                            │                          │
    │── OrderCreatedEvent ────→ │                          │
    │   (SaveChanges 後發送)      │ TX-2: 建立支付記錄        │
    │                            │ SaveChangesAsync()       │
    │                            │                          │
    │                            │── PaymentCompletedEvent →│
    │                            │                          │ TX-3: 扣庫存
    │                            │                          │ SaveChangesAsync()
    │                            │                          │
    │←── InventoryDeductedEvent ←──────────────────────────│
    │ TX-4: 更新訂單狀態          │                          │
    │ SaveChangesAsync()         │                          │
```

---

## 四、業務流程

```
使用者下單
    │
    ▼
[商品模組] 建立訂單 (寫入 product schema)
    │ await mediator.Publish(new OrderCreatedEvent(...))
    │ → INotificationHandler<OrderCreatedEvent>
    ▼
[支付模組] NotificationHandler 接收
    │ 執行扣款 (寫入 payment schema)
    │ Vault 取得第三方支付 API Key
    │ MinIO 上傳支付憑證
    │ await mediator.Publish(new PaymentCompletedEvent(...))
    ▼
[庫存模組] NotificationHandler 接收
    │ Redis 分散式鎖 → 扣庫存 (寫入 inventory schema)
    │ await mediator.Publish(new InventoryDeductedEvent(...))
    ▼
[商品模組] NotificationHandler 接收
    │ 更新訂單狀態為 COMPLETED
    │ 更新 Elasticsearch 索引
    │ 清除 Redis 快取
    ▼
流程完成
```

---

## 五、Domain Model（C# 13 語言特性）

```csharp
// ── Value Object ─────────────────────────────────
public record OrderId(Guid Value);
public record Money(decimal Amount, string Currency);
public record OrderLine(ProductId ProductId, int Quantity, Money UnitPrice);

// ── 狀態：Sealed Record Hierarchy + Pattern Matching ─
public abstract record OrderStatus
{
    public sealed record Created(DateTime At) : OrderStatus;
    public sealed record Paid(DateTime At, PaymentId PaymentId) : OrderStatus;
    public sealed record Completed(DateTime At) : OrderStatus;
    public sealed record Refunded(DateTime At, string Reason) : OrderStatus;
}

// ── Domain Event：Sealed Record Hierarchy ─────────
public abstract record OrderEvent
{
    public sealed record OrderCreated(
        OrderId Id, IReadOnlyList<OrderLine> Lines, Money Total
    ) : OrderEvent;

    public sealed record OrderPaid(
        OrderId Id, PaymentId PaymentId
    ) : OrderEvent;

    public sealed record OrderCancelled(
        OrderId Id, string Reason
    ) : OrderEvent;
}

// ── Integration Event（跨模組，實作 INotification）──
public record OrderCreatedEvent(
    Guid OrderId, decimal TotalAmount, string Currency
) : INotification;

public record PaymentCompletedEvent(
    Guid OrderId, Guid PaymentId, string ReceiptUrl
) : INotification;

public record InventoryDeductedEvent(
    Guid OrderId, Guid ProductId, int DeductedQuantity
) : INotification;

// ── Aggregate Root ───────────────────────────────
public sealed class Order
{
    public OrderId Id { get; private set; } = null!;
    public OrderStatus Status { get; private set; } = null!;
    public IReadOnlyList<OrderLine> Lines { get; private set; } = [];
    public Money TotalAmount { get; private set; } = null!;

    private readonly List<OrderEvent> _domainEvents = [];
    public IReadOnlyList<OrderEvent> DomainEvents => _domainEvents;
    public void ClearDomainEvents() => _domainEvents.Clear();

    public static Order Create(IReadOnlyList<OrderLine> lines)
    {
        var order = new Order
        {
            Id = new OrderId(Guid.NewGuid()),
            Lines = lines,
            TotalAmount = CalculateTotal(lines),
            Status = new OrderStatus.Created(DateTime.UtcNow)
        };
        order._domainEvents.Add(
            new OrderEvent.OrderCreated(order.Id, order.Lines, order.TotalAmount)
        );
        return order;
    }

    public void MarkPaid(PaymentId paymentId)
    {
        if (Status is not OrderStatus.Created)
            throw new DomainException("Only CREATED orders can be paid.");

        Status = new OrderStatus.Paid(DateTime.UtcNow, paymentId);
        _domainEvents.Add(new OrderEvent.OrderPaid(Id, paymentId));
    }

    public void Complete()
    {
        if (Status is not OrderStatus.Paid)
            throw new DomainException("Only PAID orders can be completed.");

        Status = new OrderStatus.Completed(DateTime.UtcNow);
    }
}
```

---

## 六、事件機制詳解

### 6.1 MediatR CQRS + Event 統一管線

```
MediatR 三種訊息類型
─────────────────────
IRequest<T>       → Command / Query（一對一，有回傳值）
INotification     → Event（一對多，無回傳值）

PlaceOrderCommand : IRequest<OrderId>       → 1 個 Handler
SearchProductQuery : IRequest<PagedResult>   → 1 個 Handler
OrderCreatedEvent : INotification            → N 個 Handler（跨模組廣播）
```

### 6.2 發送端（商品模組 — Command Handler）

```csharp
public class PlaceOrderCommandHandler
    : IRequestHandler<PlaceOrderCommand, OrderId>
{
    private readonly IOrderWriteRepository _repo;
    private readonly IPublisher _publisher;

    public PlaceOrderCommandHandler(
        IOrderWriteRepository repo, IPublisher publisher)
    {
        _repo = repo;
        _publisher = publisher;
    }

    public async Task<OrderId> Handle(
        PlaceOrderCommand command, CancellationToken ct)
    {
        var order = Order.Create(command.Lines);
        await _repo.SaveAsync(order, ct);

        // 交易成功後發送 Integration Event
        // 由 SaveChangesInterceptor 或手動觸發
        await _publisher.Publish(
            new OrderCreatedEvent(
                order.Id.Value,
                order.TotalAmount.Amount,
                order.TotalAmount.Currency),
            ct);

        order.ClearDomainEvents();
        return order.Id;
    }
}
```

### 6.3 接收端（支付模組 — Notification Handler）

```csharp
public class OrderCreatedHandler
    : INotificationHandler<OrderCreatedEvent>
{
    private readonly IMediator _mediator;

    public OrderCreatedHandler(IMediator mediator)
    {
        _mediator = mediator;
    }

    public async Task Handle(
        OrderCreatedEvent notification, CancellationToken ct)
    {
        // 接收跨模組事件 → 觸發本模組 Command
        await _mediator.Send(
            new ProcessPaymentCommand(
                notification.OrderId,
                notification.TotalAmount,
                notification.Currency),
            ct);
    }
}
```

### 6.4 確保交易提交後才發事件

```csharp
// 方式一：EF Core SaveChanges Interceptor
public class DomainEventDispatchInterceptor : SaveChangesInterceptor
{
    private readonly IPublisher _publisher;

    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData,
        int result,
        CancellationToken ct = default)
    {
        var dbContext = eventData.Context!;

        // 收集所有 Aggregate Root 的 Domain Events
        var aggregates = dbContext.ChangeTracker
            .Entries<IAggregateRoot>()
            .Where(e => e.Entity.DomainEvents.Count > 0)
            .Select(e => e.Entity)
            .ToList();

        var events = aggregates
            .SelectMany(a => a.DomainEvents)
            .ToList();

        // 清除已收集的事件
        aggregates.ForEach(a => a.ClearDomainEvents());

        // SaveChanges 成功後才發送
        foreach (var domainEvent in events)
        {
            await _publisher.Publish(
                MapToIntegrationEvent(domainEvent), ct);
        }

        return result;
    }
}

// 方式二：Outbox Pattern（更可靠）
// 事件先寫入 outbox 表（同一交易）
// Background Service 定期掃描 outbox → Publish
// 確保 at-least-once delivery
```

### 6.5 Outbox Pattern 實作（補償 MediatR 無內建事件日誌）

```csharp
// Outbox 表
public class OutboxMessage
{
    public Guid Id { get; set; }
    public string EventType { get; set; } = null!;
    public string Payload { get; set; } = null!;   // JSON
    public DateTime CreatedAt { get; set; }
    public DateTime? ProcessedAt { get; set; }
}

// Background Service 定期處理未發送事件
public class OutboxProcessor : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            // 查詢 ProcessedAt IS NULL 的事件
            // 反序列化 → mediator.Publish()
            // 標記 ProcessedAt
            await Task.Delay(TimeSpan.FromSeconds(5), ct);
        }
    }
}
```

---

## 七、Schema 隔離策略

```csharp
// 各模組獨立 DbContext，指定不同 Schema
public class ProductDbContext : DbContext
{
    protected override void OnModelCreating(ModelBuilder builder)
    {
        builder.HasDefaultSchema("product");
        builder.ApplyConfigurationsFromAssembly(
            typeof(ProductDbContext).Assembly);
    }
}

public class PaymentDbContext : DbContext
{
    protected override void OnModelCreating(ModelBuilder builder)
    {
        builder.HasDefaultSchema("payment");
        builder.ApplyConfigurationsFromAssembly(
            typeof(PaymentDbContext).Assembly);
    }
}

public class InventoryDbContext : DbContext
{
    protected override void OnModelCreating(ModelBuilder builder)
    {
        builder.HasDefaultSchema("inventory");
        builder.ApplyConfigurationsFromAssembly(
            typeof(InventoryDbContext).Assembly);
    }
}
```

```csharp
// Program.cs — 三個 DbContext 共用同一個連線字串
var connectionString = builder.Configuration
    .GetConnectionString("DefaultConnection");

services.AddDbContext<ProductDbContext>(o =>
    o.UseNpgsql(connectionString));
services.AddDbContext<PaymentDbContext>(o =>
    o.UseNpgsql(connectionString));
services.AddDbContext<InventoryDbContext>(o =>
    o.UseNpgsql(connectionString));
```

```csharp
// EF Core Migration 分離（各 DbContext 獨立 migration 歷程）
// dotnet ef migrations add Init --context ProductDbContext --output-dir Migrations/Product
// dotnet ef migrations add Init --context PaymentDbContext --output-dir Migrations/Payment
// dotnet ef migrations add Init --context InventoryDbContext --output-dir Migrations/Inventory
```

---

## 八、Port / Adapter 快速切換一覽表

| Outbound Port | Real Adapter (Testcontainers) | Fake Adapter (Unit Test) | 替代方案 Adapter |
|----------------|-------------------------------|--------------------------|-------------------|
| `IOrderWriteRepository` | `EfOrderRepository` + PostgreSQL | `InMemoryOrderRepository` | — |
| `IOrderReadRepository` | `EfOrderReadRepository` + PG | `InMemoryOrderReadRepository` | Dapper Raw SQL |
| `ISearchPort` | `ElasticSearchAdapter` + ES | `InMemorySearchAdapter` | `EfSearchAdapter` (降級) |
| `ICachePort` | `RedisCacheAdapter` + Redis | `InMemoryCacheAdapter` | `MemoryCacheAdapter` (IMemoryCache) |
| `IObjectStorage` | `MinioStorageAdapter` + MinIO | `InMemoryStorageAdapter` | `S3StorageAdapter` (AWS) |
| `ISecretProvider` | `VaultSecretProvider` + Vault | `ConfigSecretProvider` (appsettings) | `AzureKeyVaultProvider` |
| `IDistributedLock` | `RedisLockAdapter` + Redis | `SemaphoreSlimLockAdapter` | `EfPessimisticLockAdapter` |
| `IAuthService` | `KeycloakAuthAdapter` + KC | `StubAuthHandler` (全放行) | `Auth0AuthAdapter` |

### 切換機制

```csharp
// Program.cs — 根據環境切換 Adapter 注入
if (builder.Environment.IsProduction())
{
    services.AddSingleton<ICachePort, RedisCacheAdapter>();
    services.AddSingleton<ISecretProvider, VaultSecretProvider>();
}
else if (builder.Environment.IsEnvironment("Testing"))
{
    // Testcontainers 已啟動容器，注入 Real Adapter + 容器連線
    services.AddSingleton<ICachePort>(sp =>
        new RedisCacheAdapter(testContainerConnectionString));
}
else // Development
{
    services.AddSingleton<ICachePort, MemoryCacheAdapter>();
    services.AddSingleton<ISecretProvider, ConfigSecretProvider>();
}
```

---

## 九、Solution 結構

```
ECommerceMonolith.sln
│
├── src/
│   ├── SharedKernel/
│   │   ├── SharedKernel.Domain/
│   │   │   ├── ValueObjects/               # Money.cs, Quantity.cs (record)
│   │   │   ├── Interfaces/                 # IAggregateRoot, IDomainEvent
│   │   │   └── Ports/                      # IObjectStorage, ISecretProvider
│   │   └── SharedKernel.Contracts/
│   │       └── Events/                     # OrderCreatedEvent : INotification
│   │                                       # PaymentCompletedEvent : INotification
│   │                                       # InventoryDeductedEvent : INotification
│   │
│   ├── Modules/
│   │   ├── Product/
│   │   │   ├── Product.Domain/             # 零外部依賴
│   │   │   │   ├── Model/                  # Order (Aggregate), Product, OrderStatus
│   │   │   │   ├── Events/                 # OrderEvent (internal Domain Event)
│   │   │   │   ├── Ports/
│   │   │   │   │   ├── Inbound/            # IPlaceOrderUseCase, ISearchProductUseCase
│   │   │   │   │   └── Outbound/           # IOrderWriteRepo, ISearchPort, ICachePort
│   │   │   │   └── Services/               # PricingService
│   │   │   │
│   │   │   ├── Product.Application/        # MediatR Handlers
│   │   │   │   ├── Commands/               # PlaceOrderCommandHandler
│   │   │   │   ├── Queries/                # SearchProductQueryHandler
│   │   │   │   ├── EventHandlers/          # InventoryDeductedHandler : INotificationHandler
│   │   │   │   └── Behaviors/              # ValidationBehavior, LoggingBehavior
│   │   │   │
│   │   │   ├── Product.Infrastructure/     # Driven Adapters
│   │   │   │   ├── Persistence/
│   │   │   │   │   ├── ProductDbContext.cs
│   │   │   │   │   ├── EfOrderRepository.cs
│   │   │   │   │   ├── Configurations/     # IEntityTypeConfiguration<>
│   │   │   │   │   └── Migrations/
│   │   │   │   ├── Search/                 # ElasticSearchAdapter : ISearchPort
│   │   │   │   ├── Cache/                  # RedisCacheAdapter : ICachePort
│   │   │   │   └── Storage/                # MinioStorageAdapter : IObjectStorage
│   │   │   │
│   │   │   └── Product.Module/             # 模組 DI 註冊入口
│   │   │       └── ProductModuleExtensions.cs  # services.AddProductModule()
│   │   │
│   │   ├── Payment/
│   │   │   ├── Payment.Domain/
│   │   │   │   ├── Model/                  # Payment, IdempotencyKey
│   │   │   │   ├── Ports/Outbound/         # IPaymentWriteRepo, ISecretProvider
│   │   │   │   └── Services/               # PaymentValidationService
│   │   │   ├── Payment.Application/
│   │   │   │   ├── Commands/               # ProcessPaymentCommandHandler
│   │   │   │   ├── Queries/                # GetPaymentStatusQueryHandler
│   │   │   │   └── EventHandlers/          # OrderCreatedHandler : INotificationHandler
│   │   │   ├── Payment.Infrastructure/
│   │   │   │   ├── Persistence/            # PaymentDbContext
│   │   │   │   ├── Storage/                # MinioReceiptAdapter
│   │   │   │   └── Secret/                 # VaultSecretProvider
│   │   │   └── Payment.Module/
│   │   │       └── PaymentModuleExtensions.cs
│   │   │
│   │   └── Inventory/
│   │       ├── Inventory.Domain/
│   │       │   ├── Model/                  # Stock, StockLevel, Reservation
│   │       │   ├── Ports/Outbound/         # IStockWriteRepo, IDistributedLock
│   │       │   └── Services/               # StockAllocationService
│   │       ├── Inventory.Application/
│   │       │   ├── Commands/               # DeductInventoryCommandHandler
│   │       │   ├── Queries/                # GetStockLevelQueryHandler
│   │       │   └── EventHandlers/          # PaymentCompletedHandler : INotificationHandler
│   │       ├── Inventory.Infrastructure/
│   │       │   ├── Persistence/            # InventoryDbContext
│   │       │   ├── Lock/                   # RedisLockAdapter : IDistributedLock
│   │       │   └── Secret/                 # VaultSecretProvider
│   │       └── Inventory.Module/
│   │           └── InventoryModuleExtensions.cs
│   │
│   ├── Infrastructure/                     # 全域基礎設施
│   │   ├── Auth/                           # Keycloak JWT Bearer 設定
│   │   ├── Persistence/                    # Outbox 表 + OutboxProcessor
│   │   └── Observability/                  # OpenTelemetry
│   │
│   └── WebApi/                             # 啟動專案 (Host)
│       ├── Endpoints/
│       │   ├── ProductEndpoints.cs          # app.MapGroup("/api/products")
│       │   ├── OrderEndpoints.cs            # app.MapGroup("/api/orders")
│       │   ├── PaymentEndpoints.cs
│       │   └── InventoryEndpoints.cs
│       ├── Program.cs
│       ├── appsettings.json
│       └── appsettings.{env}.json
│
└── tests/
    ├── Product.Domain.Tests/               # 純 Unit Test，無容器
    ├── Product.Application.Tests/          # MediatR Handler + NSubstitute
    ├── Product.Infrastructure.Tests/       # Testcontainers per-adapter
    │
    ├── Payment.Domain.Tests/
    ├── Payment.Application.Tests/
    ├── Payment.Infrastructure.Tests/
    │
    ├── Inventory.Domain.Tests/
    ├── Inventory.Application.Tests/
    ├── Inventory.Infrastructure.Tests/
    │
    ├── EndToEnd.Tests/                     # 全鏈路 (6 容器)
    │   └── Fixtures/
    │       └── SharedContainerFixture.cs   # IAsyncLifetime
    │
    ├── Architecture.Tests/                 # NetArchTest 分層規則
    │
    └── TestInfrastructure/                 # 測試共用
        ├── Containers/                     # 容器定義
        ├── Fakes/                          # InMemory Adapter 實作
        ├── Fixtures/                       # 測試資料工廠
        └── Auth/                           # StubAuthHandler
```

---

## 十、Testcontainers 使用模式

### 10.1 容器生命週期（xUnit）

```
┌───────────────────────────────────────────────────┐
│  SharedContainerFixture : IAsyncLifetime           │
│                                                   │
│  InitializeAsync()                                │
│    → 啟動 PostgreSQL                              │
│    → 啟動 Redis                                   │
│    → 啟動 Elasticsearch                           │
│    → 啟動 MinIO                                   │
│    → 啟動 Keycloak                                │
│    → 啟動 Vault                                   │
│                                                   │
│  DisposeAsync()                                   │
│    → 停止並清理所有容器                             │
└───────────────────────┬───────────────────────────┘
                        │
        [CollectionDefinition("Containers")]
                        │
          ┌─────────────┼─────────────────┐
          │             │                 │
   Product Tests  Payment Tests   Inventory Tests
```

### 10.2 WebApplicationFactory 整合

```csharp
public class ECommerceWebFactory : WebApplicationFactory<Program>
{
    private readonly SharedContainerFixture _containers;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureTestServices(services =>
        {
            // 覆寫 DbContext 連線 → Testcontainers PostgreSQL
            services.RemoveAll<DbContextOptions<ProductDbContext>>();
            services.AddDbContext<ProductDbContext>(o =>
                o.UseNpgsql(_containers.PostgresConnectionString));

            services.RemoveAll<DbContextOptions<PaymentDbContext>>();
            services.AddDbContext<PaymentDbContext>(o =>
                o.UseNpgsql(_containers.PostgresConnectionString));

            services.RemoveAll<DbContextOptions<InventoryDbContext>>();
            services.AddDbContext<InventoryDbContext>(o =>
                o.UseNpgsql(_containers.PostgresConnectionString));

            // 覆寫 Redis → Testcontainers Redis
            services.RemoveAll<ICachePort>();
            services.AddSingleton<ICachePort>(
                new RedisCacheAdapter(_containers.RedisConnectionString));

            // 覆寫 Vault → Testcontainers Vault
            services.RemoveAll<ISecretProvider>();
            services.AddSingleton<ISecretProvider>(
                new VaultSecretProvider(_containers.VaultUri,
                                       _containers.VaultToken));
        });
    }
}
```

### 10.3 模組 DI 註冊模式

```csharp
// Program.cs — 每個模組獨立註冊，清晰的組裝點
var builder = WebApplication.CreateBuilder(args);

// 模組註冊
builder.Services.AddProductModule(builder.Configuration);
builder.Services.AddPaymentModule(builder.Configuration);
builder.Services.AddInventoryModule(builder.Configuration);

// 全域基礎設施
builder.Services.AddKeycloakAuth(builder.Configuration);
builder.Services.AddOutboxProcessor();

// MediatR（掃描所有模組 Assembly）
builder.Services.AddMediatR(cfg =>
{
    cfg.RegisterServicesFromAssemblies(
        typeof(Product.Application.AssemblyMarker).Assembly,
        typeof(Payment.Application.AssemblyMarker).Assembly,
        typeof(Inventory.Application.AssemblyMarker).Assembly);
    cfg.AddBehavior(typeof(IPipelineBehavior<,>),
                    typeof(ValidationBehavior<,>));
    cfg.AddBehavior(typeof(IPipelineBehavior<,>),
                    typeof(LoggingBehavior<,>));
});

var app = builder.Build();

// Minimal API Endpoints
app.MapProductEndpoints();
app.MapPaymentEndpoints();
app.MapInventoryEndpoints();

app.Run();
```

---

## 十一、測試分層策略

### 測試金字塔

```
                        ╱╲
                       ╱  ╲          E2E Test
                      ╱ 少 ╲         WebApplicationFactory + 6 容器
                     ╱──────╲        MediatR 事件串接全模組
                    ╱        ╲
                   ╱   中等    ╲      Integration Test (per Adapter)
                  ╱            ╲     每個 Adapter 配對一個容器
                 ╱──────────────╲    Testcontainers × 1~2
                ╱                ╲
               ╱       大量       ╲   Unit Test (Domain + Application)
              ╱                    ╲  NSubstitute + InMemory Adapter
             ╱──────────────────────╲ 純 xUnit
```

### 各層測試對照

| 測試層級 | 測試對象 | 使用容器 | 速度 |
|----------|----------|----------|------|
| Unit — Domain | Aggregate 業務規則、Domain Service | 無 | <1ms/test |
| Unit — Application | MediatR Handler + NSubstitute | 無 | <5ms/test |
| Integration — Adapter | 單一 Adapter vs 真實基礎設施 | 1~2 個 | ~1s/test |
| Integration — Module | 單模組 MediatR 管線 | 2~3 個 | ~3s/test |
| E2E — 全鏈路 | HTTP → MediatR → 跨模組事件 → 驗證 | 6 個 | ~10s/test |
| Architecture | NetArchTest 模組邊界 | 無 | <1s/test |

---

## 十二、章節規劃

### 第一章：Solution 骨架 (Day 1)

**1.1 .NET 9 Solution 搭建**
- Multi-project 結構（SharedKernel + 3 Modules + WebApi）
- Directory.Build.props 統一 NuGet 版本
- 每模組 4 層（Domain / Application / Infrastructure / Module）

**1.2 MediatR 管線設定**
- Command / Query / Notification 註冊
- `ValidationBehavior`（FluentValidation 整合）
- `LoggingBehavior`

**1.3 Shared Kernel**
- Value Object record：`Money`、`Quantity`
- Integration Event：`OrderCreatedEvent : INotification`
- 共用 Port：`IObjectStorage`、`ISecretProvider`
- `IAggregateRoot` 介面（含 DomainEvents 收集）

**1.4 NetArchTest 守門員**
- Product.Domain 不得引用 EF Core / MediatR
- Payment.Domain 不得引用 Product.Domain
- 所有 Outbound Port 必須在 Domain 層定義
- CI 中自動執行

---

### 第二章：商品模組 — Domain & CQRS (Day 2-3)

**2.1 Domain Model 建構**
- `Order` Aggregate Root（class，內部狀態管理）
- `Product` Entity
- Sealed record hierarchy：`OrderStatus`、`OrderEvent`
- Domain Service：`PricingService`
- 純 xUnit 測試：狀態流轉、業務規則

**2.2 CQRS — Command Side (MediatR IRequest)**
- `PlaceOrderCommand` → `PlaceOrderCommandHandler`
- Handler 透過 `IOrderWriteRepository` 寫入
- Unit Test：NSubstitute mock Port

**2.3 CQRS — Query Side (MediatR IRequest)**
- `SearchProductQuery` → `SearchProductQueryHandler`
- Handler 透過 `ISearchPort` + `ICachePort` 讀取
- Unit Test with `InMemorySearchAdapter`

**2.4 Adapter — PostgreSQL (EF Core)**
- `ProductDbContext`（Schema: product）
- `EfOrderRepository` : `IOrderWriteRepository`
- EF Core Entity ↔ Domain Model 映射
- Testcontainers：`PostgreSqlContainer`
- Contract Test：同一份測試跑 InMemory + EF Core

**2.5 Adapter — Elasticsearch**
- `ElasticSearchAdapter` : `ISearchPort`
- Testcontainers：`ElasticsearchContainer`
- 測試：索引建立、全文檢索、分面篩選

**2.6 Adapter — Redis**
- `RedisCacheAdapter` : `ICachePort`
- Testcontainers：`RedisContainer`
- 測試：Cache Aside Pattern、TTL

**2.7 Adapter — MinIO**
- `MinioStorageAdapter` : `IObjectStorage`
- Testcontainers：`GenericContainerBuilder` + `minio/minio`
- 測試：商品圖片上傳、Presigned URL

**2.8 Adapter — Keycloak**
- ASP.NET Core JWT Bearer Authentication
- Testcontainers：Keycloak Container + realm import
- 測試：401 / 403 / 200 驗證
- `StubAuthHandler` 對照

---

### 第三章：支付模組 — INotificationHandler & Secrets (Day 4-5)

**3.1 Domain Model**
- `Payment` Aggregate Root、`IdempotencyKey` Value Object
- Sealed record：`PaymentStatus`
- Unit Test：冪等性、金額驗證

**3.2 事件接收 — INotificationHandler**
- `OrderCreatedHandler : INotificationHandler<OrderCreatedEvent>`
- 接收跨模組事件 → 觸發 `ProcessPaymentCommand`

**3.3 確保交易後發事件**
- `SaveChangesInterceptor` 實作
- Outbox Pattern 實作（EF Core 同交易寫入 outbox 表）
- `OutboxProcessor` BackgroundService

**3.4 Adapter — Vault**
- `VaultSecretProvider` : `ISecretProvider`
- Testcontainers：`GenericContainerBuilder` + `hashicorp/vault` dev mode
- 測試：啟動時注入第三方支付 API Key
- 切換展示：`ConfigSecretProvider`（appsettings.json）

**3.5 Adapter — MinIO (收據歸檔)**
- 複用 `IObjectStorage`
- 支付完成 → 上傳收據 PDF

**3.6 事件發送**
- 支付成功 → `await _publisher.Publish(new PaymentCompletedEvent(...))`
- 支付失敗 → `PaymentFailedEvent`

---

### 第四章：庫存模組 — 併發控制 (Day 5-6)

**4.1 Domain Model**
- `Stock` Aggregate Root（EF Core Concurrency Token 樂觀鎖）
- `StockLevel`、`Reservation` Value Object
- Domain Service：`StockAllocationService`
- Unit Test：庫存不足拋 `DomainException`

**4.2 事件接收**
- `PaymentCompletedHandler : INotificationHandler<PaymentCompletedEvent>`
- 觸發 `DeductInventoryCommand`

**4.3 Adapter — Redis 分散式鎖**
- `RedisLockAdapter` : `IDistributedLock`
- Testcontainers：Redis Container
- 測試：併發扣庫存 → 鎖保護 → 最終庫存正確
- 切換展示：`EfPessimisticLockAdapter`（SELECT FOR UPDATE）

**4.4 Adapter — Vault 動態密鑰**
- Vault Database Secret Engine → 臨時 DB 帳密
- 測試：lease renewal、credential rotation

**4.5 事件發送**
- 扣庫存成功 → `InventoryDeductedEvent`
- 庫存不足 → `InventoryDeductionFailedEvent`

---

### 第五章：全鏈路整合 (Day 7)

**5.1 SharedContainerFixture**
- `IAsyncLifetime` 管理 6 個容器
- 容器啟動順序與健康檢查
- `ECommerceWebFactory` 覆寫所有連線字串

**5.2 Happy Path E2E**
```
POST /api/orders (JWT from Keycloak)
    → MediatR: PlaceOrderCommand
    → SaveChanges → ProductDbContext
    → IPublisher.Publish(OrderCreatedEvent)
        → OrderCreatedHandler (Payment Module)
        → ProcessPaymentCommand
        → Vault: get API key
        → MinIO: upload receipt
        → IPublisher.Publish(PaymentCompletedEvent)
            → PaymentCompletedHandler (Inventory Module)
            → DeductInventoryCommand
            → Redis: acquire lock
            → InventoryDbContext: deduct stock
            → IPublisher.Publish(InventoryDeductedEvent)
                → InventoryDeductedHandler (Product Module)
                → Update order status → COMPLETED
                → Update ES index
                → Invalidate Redis cache
```

**5.3 Saga 補償**
- 支付成功但庫存不足 → `InventoryDeductionFailedEvent` → 退款
- Outbox 重發測試
- 最終一致性驗證

**5.4 Profile 切換展示**
- `Testing-Full`：6 個容器
- `Testing-Lite`：InMemory Adapter（無容器）
- 同一套測試，兩個設定都通過

---

### 第六章：模組邊界驗證 & 進階 (Day 8)

**6.1 NetArchTest 模組邊界**
- Product.Domain 不得引用 Payment.* 或 Inventory.*
- Domain 層不依賴 EF Core / MediatR / ASP.NET Core
- Infrastructure 必須實作 Domain.Ports.Outbound 介面

**6.2 Contract Test — Port 行為契約**
- 每個 Outbound Port 一套抽象測試基底
- InMemory Adapter 和 Real Adapter 各跑一次
- 確保 Fake 與 Real 行為一致

**6.3 BDD Reqnroll 整合**
```gherkin
Feature: 商品訂購流程

  Scenario: 成功訂購並扣庫存
    Given 商品 "iPhone 16" 庫存為 100
    And 使用者 "buyer01" 已通過 Keycloak 認證
    When 使用者下單購買 1 件 "iPhone 16"
    And 支付成功
    Then 庫存應減少為 99
    And 訂單狀態應為 "COMPLETED"
    And 支付憑證應存在於 MinIO

  Scenario: 庫存不足觸發退款
    Given 商品 "iPhone 16" 庫存為 0
    When 使用者下單購買 1 件 "iPhone 16"
    And 支付成功
    Then 應觸發退款流程
    And 訂單狀態應為 "REFUNDED"
```

**6.4 CI/CD (GitHub Actions)**
- 測試分群：`[Trait("Category", "Unit")]` / `Integration` / `E2E`
- `dotnet test --filter Category=Unit` 快速回饋
- E2E 僅在 PR merge 或 nightly build 執行

**6.5 未來拆分微服務路徑**
```
Step 1: Schema 隔離 → 獨立 PostgreSQL 實例
Step 2: MediatR INotification → MassTransit Kafka（換 Adapter）
Step 3: 各模組獨立打包 → docker-compose / K8s
```

---

## 十三、Java 版 vs .NET 版關鍵差異

| 面向 | Java (Spring) | .NET Core | 備註 |
|------|--------------|-----------|------|
| 事件匯流排 | `ApplicationEventPublisher` | `MediatR IPublisher` | 功能等價 |
| 交易後發事件 | `@TransactionalEventListener(AFTER_COMMIT)` | `SaveChangesInterceptor` | .NET 需手動實作 |
| 事件持久化 | Spring Modulith Event Publication Log | Outbox Pattern (自行實作) | Java 版開箱即用 |
| 模組邊界驗證 | Spring Modulith `ApplicationModuleTest` | NetArchTest (手動規則) | Java 版更完整 |
| CQRS | 手動 Handler | MediatR (Command + Query + Event 統一) | .NET 更統一 |
| 模組 DI 註冊 | `@Configuration` per module | `services.AddXxxModule()` Extension | 等價 |
| Minimal API | 無（Controller） | ✅ `app.MapGroup()` | .NET 特有 |

---

## 十四、可行性與風險評估

| 面向         | 評估 |
|--------------|------|
| 技術可行性   | ✅ MediatR + EF Core + Testcontainers for .NET 全部成熟穩定 |
| 容器精簡     | ✅ 6 個容器，啟動約 15-20 秒 |
| 事件可靠性   | ⚠️ MediatR 無內建事件日誌，需自行實作 Outbox Pattern |
| 模組邊界     | ⚠️ 無 Spring Modulith 對等物，需靠 NetArchTest + 團隊紀律 |
| CQRS 統一性  | ✅ MediatR 一套管線統一 Command / Query / Event |
| 未來可拆分   | ✅ 模組邊界乾淨，MediatR → MassTransit 可切換 |
| 硬體需求     | ⚠️ 6 容器 + IDE → 建議 12GB+ RAM |
| 開發時間     | 完整教程含程式碼約 8 個工作天 |
