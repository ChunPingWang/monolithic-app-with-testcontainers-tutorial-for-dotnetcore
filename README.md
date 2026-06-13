# ECommerce 模組化單體應用 — 從零開始學

> 一個 **可實際運行的教學工程**，把 DDD、模組化單體、CQRS、Outbox、Hexagonal Architecture、Testcontainers
> 等概念用 .NET 10 RC + ASP.NET Core 9 + MediatR 完整串起來。每個概念都對應到具體
> 程式碼路徑與測試，可以邊讀邊跑邊改。

---

## 目錄

1. [這份專案在教什麼？](#這份專案在教什麼)
2. [環境準備](#環境準備)
3. [5 分鐘上手](#5-分鐘上手)
4. [專案地圖](#專案地圖)
5. [核心概念逐一拆解](#核心概念逐一拆解)
6. [六章節學習路徑](#六章節學習路徑)
7. [實際執行 WebApi](#實際執行-webapi)
8. [測試金字塔](#測試金字塔)
9. [常見初學者誤區](#常見初學者誤區)
10. [專有名詞表](#專有名詞表)
11. [延伸閱讀](#延伸閱讀)

---

## 這份專案在教什麼？

想像一間小公司有 3 個團隊（商品、支付、庫存），各自寫自己的程式碼，但因為公司還
不大，把全部塞在 **一個部署單元**裡。怎麼讓他們同住一個屋簷下、又保持各自獨立、
未來人多了還能拆成微服務？

這就是 **模組化單體（Modular Monolith）**。本專案用一個電商下單流程示範它：

```
使用者下單 (POST /api/orders)
       │
       ▼
   [商品模組]  建立 Order Aggregate（DDD 聚合根）
       │      狀態：Created
       │
       │  ── OrderCreatedEvent ───→ [支付模組]
       │                                │
       │                                │  扣款（StubGateway）
       │                                │  從 Vault 拿 API Key
       │                                │  上傳收據到 MinIO
       │                                │  狀態：Succeeded
       │                                │
       │  ←── PaymentCompletedEvent ────┘
       │              │
       │              ▼
       │         [庫存模組]  Redis 分散式鎖 → 扣庫存
       │              │
       │  ←── InventoryDeductedEvent ───┘
       │
       ▼
   [商品模組]  Order.MarkPaid() → Order.Complete()
              狀態：Completed
```

沿路會遇到 **真實系統的痛點**：

| 痛點 | 本專案怎麼解 | 對應檔案 |
|------|------------|---------|
| 跨模組事件怎麼傳？ | MediatR `INotification` + `IPublisher` | `SharedKernel.Contracts/Events/` |
| 進程崩潰會丟事件嗎？ | **Outbox Pattern** — 事件與業務狀態同交易寫 DB | `Persistence/PaymentOutbox.cs` |
| 同一筆事件處理兩次怎辦？ | **Idempotency Key** + Outbox `ProcessedAt` 標記 | `ProcessPaymentCommandHandler.cs` |
| 領域事件如何自動派送？ | **SaveChangesInterceptor** + `DomainEventCollector` | `Persistence/DomainEventDispatchInterceptor.cs` |
| 多執行緒同時扣庫存如何避免超賣？ | **Redis 分散式鎖**（Lua 釋放腳本，防誤刪別人的鎖） | `Lock/RedisLockAdapter.cs` |
| 跨模組事件處理器執行順序保證？ | 把必要資料放進事件 payload（不靠順序） | `PaymentCompletedEvent.cs` (Lines 欄位) |
| API 沒做認證就上線了？ | Keycloak JWT + `FailShutHandler`（沒設定就拒絕一切） | `Auth/KeycloakAuthExtensions.cs` |
| 寫測試還要 Docker？ | InMemory Fakes + Testcontainers opt-in | `tests/TestInfrastructure/Fakes/` |
| 模組界線會被破壞嗎？ | **NetArchTest** 守門員：26 條規則 | `tests/Architecture.Tests/` |

---

## 環境準備

### 必裝

| 工具 | 用途 | 安裝方式 |
|------|------|---------|
| **.NET 10 RC SDK** (`10.0.100-rc.1`) | 編譯 + 跑測試 | https://dotnet.microsoft.com/download/dotnet/10.0 |
| **Git** | 取代專案 | macOS 內建 |

### 選裝（跑 Testcontainers 整合測試才需要）

| 工具 | 用途 | 安裝方式 |
|------|------|---------|
| **Docker / Podman / Colima** | 啟動 PostgreSQL / Redis / Keycloak 等容器 | Docker Desktop 或 `brew install colima` |

> 如果沒裝 Docker，整合測試會 **自動 Skip**（DockerProbe.cs 偵測 socket）。
> 純單元測試 + E2E（InMemory 模式）+ BDD 都不需要 Docker。

### 驗證環境

```bash
dotnet --version           # 應顯示 10.0.100-rc.x
dotnet --list-sdks         # 確認 10.0 在列表中
```

---

## 5 分鐘上手

```bash
# 1. 編譯（會自動下載 NuGet 套件）
dotnet build

# 2. 跑全部測試（無 Docker 也能跑大部分）
dotnet test

# 3. 啟動 WebApi
dotnet run --project src/WebApi/ECommerce.WebApi

# 4. 在另一個終端機探索 API
curl http://localhost:5099/health         # → {"status":"ok"}
curl http://localhost:5099/               # → modules list
curl http://localhost:5099/openapi/v1.json | head -20
```

> **預期：** 步驟 2 顯示 `78 passed, 12 skipped, 0 failed`。Skipped 全是需要 Docker 的測試。

---

## 專案地圖

```
src/                                  ← 生產程式碼
├── SharedKernel/                     ← 跨模組共用的「契約」與「Domain 基礎」
│   ├── SharedKernel.Domain/          ← 純 Domain 概念：IAggregateRoot, Money, IOutbox
│   └── SharedKernel.Contracts/       ← 模組對話用的整合事件 + MediatR Behaviors
│
├── Modules/                          ← 三個獨立模組（未來可拆成微服務）
│   ├── Product/
│   │   ├── Product.Domain/           ← Order/Product Aggregate, Domain Events
│   │   ├── Product.Application/      ← CQRS Handlers, Mappers（純應用邏輯）
│   │   ├── Product.Infrastructure/   ← EF Core, Redis, ES, MinIO 適配器
│   │   └── Product.Module/           ← 模組 DI 註冊入口
│   ├── Payment/
│   │   ├── Payment.Domain/           ← Payment Aggregate, IdempotencyKey
│   │   ├── Payment.Application/      ← ProcessPaymentCommand 等
│   │   ├── Payment.Infrastructure/   ← VaultSecretProvider, StubGateway, Outbox
│   │   └── Payment.Module/
│   └── Inventory/
│       ├── Inventory.Domain/         ← Stock Aggregate, IDistributedLock
│       ├── Inventory.Application/    ← DeductInventoryCommand 等
│       ├── Inventory.Infrastructure/ ← RedisLockAdapter, SemaphoreLockAdapter
│       └── Inventory.Module/
│
├── Infrastructure/
│   └── Infrastructure.Web/           ← Keycloak JWT + StubAuthHandler
│
└── WebApi/
    └── ECommerce.WebApi/             ← Minimal API host（組裝所有模組）
        ├── Program.cs                ← 唯一的 entry point
        ├── Endpoints/                ← REST endpoints
        └── appsettings.json

tests/
├── *.Domain.Tests/                   ← 純單元測試，no I/O
├── *.Application.Tests/              ← NSubstitute mock Ports
├── *.Infrastructure.Tests/           ← Testcontainers 整合測試（Docker-gated）
├── EndToEnd.Tests/                   ← WebApplicationFactory + InMemory Fakes
├── Bdd.Tests/                        ← Reqnroll Gherkin 場景
├── Architecture.Tests/               ← NetArchTest 模組邊界守門員
└── TestInfrastructure/               ← 共用 Fakes + DockerProbe
```

### 為什麼每個模組要拆 4 層？

| 層 | 做什麼 | 不能依賴什麼 |
|----|--------|------------|
| **.Domain** | 純業務規則（Aggregate、Value Object、Port 介面定義） | EF Core / MediatR / ASP.NET Core / 其他模組 |
| **.Application** | 用例（Command/Query Handler）、Event 處理 | EF Core / ASP.NET Core / **自己的 Infrastructure** |
| **.Infrastructure** | 外部資源實作（EF Core DbContext、Redis client） | 其他模組的 Infrastructure |
| **.Module** | DI 註冊入口（`services.AddProductModule()`） | — |

這就是 **Hexagonal Architecture（六角形架構）**：Domain 在中心，Infrastructure
在外圈，靠 Port（介面）連接。Domain 永遠不知道資料庫存在 — 它只認 `IOrderWriteRepository`。

> 上面這些規則由 `tests/Architecture.Tests` 用 `NetArchTest.Rules` **強制**。
> 如果你把 EF Core 引入 Domain，CI 立刻紅燈。試試看：在 Order.cs 加 `using Microsoft.EntityFrameworkCore;` → 跑 Architecture.Tests → 立刻看到 `Domain_layer_must_not_depend_on_*` 失敗。

---

## 核心概念逐一拆解

每個小節都附「在程式碼哪裡看」的指引。建議用 IDE 邊開檔案邊讀。

### 1. Value Object（值物件）

> **「兩個 100 元相等嗎？」** → Value Object 用值比較，不用 reference。

```csharp
// src/SharedKernel/SharedKernel.Domain/ValueObjects/Money.cs
public sealed record Money(decimal Amount, string Currency)
{
    public Money Add(Money other) { /* 拒絕幣別不同 */ }
    public static Money operator +(Money l, Money r) => l.Add(r);
}
```

關鍵：用 `record` 自動生成 value-based equality。`new Money(100, "TWD") == new Money(100, "TWD")` 是 `true`。

### 2. Aggregate Root（聚合根）

> Aggregate Root 是 **一致性邊界**：保證業務不變量不被破壞。

```csharp
// src/Modules/Product/Product.Domain/Model/Order.cs
public sealed class Order : IAggregateRoot
{
    public static Order Create(BuyerId buyerId, IReadOnlyList<OrderLine> lines)
    {
        if (lines.Count == 0)
            throw new DomainException("Order must contain at least one line.");

        var order = new Order { /* ... */ };
        order._domainEvents.Add(
            new OrderEvent.OrderCreated(order.Id, order.BuyerId, ...));
        return order;
    }

    public void MarkPaid(PaymentId paymentId)
    {
        EnsureStatus(nameof(OrderStatus.Created), "paid");  // 狀態機規則
        StatusType = nameof(OrderStatus.Paid);
        _domainEvents.Add(new OrderEvent.OrderPaid(Id, paymentId));
    }
}
```

學習重點：
- **靜態工廠方法** (`Order.Create`)：強制構造時就符合不變量
- **私有 setter**：外界只能透過行為（method）改變狀態，不能直接賦值
- **Domain Events**：行為發生時，把「發生了什麼」記在 `_domainEvents`
- **狀態機保護**：`MarkPaid` 只在 `Created` 狀態合法，否則拋 `DomainException`

對應測試：`tests/Product.Domain.Tests/OrderAggregateTests.cs` 14 個案例。

### 3. CQRS — Command vs Query

> Command「改變狀態」，Query「讀取資料」。兩者用不同的程式路徑，職責清楚。

本專案用 **MediatR** 把 Command/Query/Event 統一管線：

```csharp
// Command（會改變狀態）
public sealed record PlaceOrderCommand(Guid BuyerId, IReadOnlyList<PlaceOrderLine> Lines)
    : IRequest<Guid>;

// Query（純讀）
public sealed record SearchProductQuery(string? Keyword, ...) : IRequest<PagedResult<ProductSearchHit>>;

// Notification（事件，一對多廣播）
public sealed record OrderCreatedEvent(...) : INotification;
```

**Handler** 被 MediatR 自動發現：

```csharp
// src/Modules/Product/Product.Application/Commands/PlaceOrderCommandHandler.cs
public sealed class PlaceOrderCommandHandler : IRequestHandler<PlaceOrderCommand, Guid>
{
    public async Task<Guid> Handle(PlaceOrderCommand command, CancellationToken ct)
    {
        var order = Order.Create(new BuyerId(command.BuyerId), lines);
        await _orderRepo.AddAsync(order, ct);
        await _orderRepo.SaveChangesAsync(ct);  // ← SaveChangesInterceptor 自動寫 outbox
        await _outboxDispatcher.DispatchPendingAsync(ct);  // ← 派送 OrderCreatedEvent
        return order.Id.Value;
    }
}
```

注意：Handler **沒有** 注入 `IPublisher`！事件派送是透過 Outbox 自動化的（下節說明）。

### 4. Ports & Adapters（六角形架構）

> Domain 定義 **要什麼**（Port），Infrastructure 提供 **怎麼做**（Adapter）。

```csharp
// Port：Domain 層定義介面，不關心實作
// src/Modules/Product/Product.Domain/Ports/Outbound/IOrderWriteRepository.cs
public interface IOrderWriteRepository
{
    Task<Order?> GetAsync(OrderId id, CancellationToken ct = default);
    Task AddAsync(Order order, CancellationToken ct = default);
    Task SaveChangesAsync(CancellationToken ct = default);
}

// Adapter（生產用）：EF Core 實作
// src/Modules/Product/Product.Infrastructure/Persistence/EfOrderRepository.cs
public sealed class EfOrderRepository : IOrderWriteRepository
{
    public EfOrderRepository(ProductDbContext db) { ... }
    // 用 EF Core 真的寫入 PostgreSQL
}

// Adapter（測試用）：純記憶體
// tests/TestInfrastructure/Fakes/Products/InMemoryOrderRepository.cs
public sealed class InMemoryOrderRepository : IOrderWriteRepository
{
    private readonly ConcurrentDictionary<OrderId, Order> _orders = new();
    // 用 Dictionary 假裝是資料庫
}
```

切換靠 DI：生產環境註冊 `EfOrderRepository`，測試環境註冊 `InMemoryOrderRepository`。
Handler 不知道也不在意。

### 5. Integration Events（跨模組事件）

> 模組 A 想告訴模組 B「我做了一件事」，**但不直接呼叫 B 的程式碼**。

```csharp
// src/SharedKernel/SharedKernel.Contracts/Events/OrderCreatedEvent.cs
public sealed record OrderCreatedEvent(
    Guid OrderId,
    Guid BuyerId,
    decimal TotalAmount,
    string Currency,
    IReadOnlyList<OrderLineItem> Lines) : IntegrationEvent;
```

每個模組 **註冊自己感興趣的事件 handler**：

```csharp
// src/Modules/Payment/Payment.Application/EventHandlers/OrderCreatedHandler.cs
public sealed class OrderCreatedHandler : INotificationHandler<OrderCreatedEvent>
{
    public async Task Handle(OrderCreatedEvent notification, CancellationToken ct)
    {
        // 訂單建立 → 觸發付款
        await _sender.Send(new ProcessPaymentCommand(...), ct);
    }
}
```

MediatR 在 `IPublisher.Publish(evt)` 時會找到 **所有** `INotificationHandler<OrderCreatedEvent>` 並依序執行。

⚠️ **陷阱**：MediatR 不保證 handler 執行順序。如果 Payment 的 handler 比
Inventory 的 handler 先跑，可能造成狀態錯亂。**本專案的解法**：把下游需要的資料
直接放進事件 payload（如 `PaymentCompletedEvent.Lines`），不依賴 handler 順序。

### 6. Outbox Pattern — 為什麼直接 `Publish` 不夠？

❌ **錯誤示範**：

```csharp
await _repo.SaveChangesAsync(ct);            // 寫資料庫
await _publisher.Publish(orderCreated, ct);  // ← 如果這之前進程崩潰，事件永遠丟了！
```

✅ **正確做法**（Outbox Pattern）：

```csharp
// 1. 業務狀態 + 事件 row 在「同一個交易」寫入
_outbox.Enqueue(eventType, json);  // 加入 EF Core 追蹤
await _repo.SaveChangesAsync(ct);  // commit：訂單 + outbox row 一起 OR 一起回滾

// 2. 派送：讀 outbox 表，發送 MediatR 事件，標記 ProcessedAt
await _dispatcher.DispatchPendingAsync(ct);
```

如果第 2 步崩潰，沒關係 — 後台的 `OutboxProcessor` BackgroundService 每 5 秒掃一次，
把 ProcessedAt 還是 null 的 row 重新發送。

對應檔案：
- 生產者：`src/Modules/Payment/Payment.Infrastructure/Persistence/PaymentOutbox.cs`
- 消費者：`src/Modules/Payment/Payment.Infrastructure/Persistence/PaymentOutboxDispatcher.cs`
- 安全網：`src/Modules/Payment/Payment.Infrastructure/Persistence/OutboxProcessor.cs`
- 測試：`tests/Payment.Application.Tests/OutboxAtLeastOnceContractTests.cs`（純單元）
- 測試：`tests/Payment.Infrastructure.Tests/Persistence/OutboxCrashRecoveryTests.cs`（Docker）

### 7. SaveChangesInterceptor — 領域事件自動派送

第 6 點裡，handler 還是要 **手動** 呼叫 `_outbox.Enqueue(...)`。能不能再進一步？

可以。**SaveChangesInterceptor** 攔截 EF Core 的 SaveChanges：

```csharp
// src/Modules/Product/Product.Infrastructure/Persistence/DomainEventDispatchInterceptor.cs
public override ValueTask<InterceptionResult<int>> SavingChangesAsync(...)
{
    var aggregates = eventData.Context.ChangeTracker
        .Entries<IAggregateRoot>()              // 找出所有變動的聚合根
        .Where(e => e.Entity.DomainEvents.Count > 0)
        .Select(e => e.Entity).ToList();

    _collector.Collect(aggregates, _outbox);    // 撈出 DomainEvents → 對應 IntegrationEvent → 寫 outbox
    return new(result);
}
```

`DomainEventCollector` 負責 **mapping 策略**：

```csharp
// src/Modules/Product/Product.Application/EventMappers/OrderDomainEventMapper.cs
public IntegrationEvent? Map(IDomainEvent domainEvent) => domainEvent switch
{
    OrderEvent.OrderCreated created => new OrderCreatedEvent(...),
    OrderEvent.OrderPaid _ => null,   // 純內部事件，不外洩
    _ => null,
};
```

於是 PlaceOrderCommandHandler 變得超乾淨：

```csharp
public async Task<Guid> Handle(PlaceOrderCommand command, CancellationToken ct)
{
    var order = Order.Create(...);
    await _orderRepo.AddAsync(order, ct);
    await _orderRepo.SaveChangesAsync(ct);  // ← Interceptor 自動寫 outbox row
    await _outboxDispatcher.DispatchPendingAsync(ct);  // ← 派送
    return order.Id.Value;
}
```

Handler 完全 **不知道** OrderCreatedEvent 的存在。它只負責「建立 Order」這個業務動作。
事件派送變成基礎設施的細節。這就是 DDD 教科書上的標準寫法。

對應測試：
- `tests/Product.Application.Tests/DomainEventToOutboxFlowTests.cs`（純單元，驗證 collector 邏輯）
- `tests/Product.Infrastructure.Tests/Persistence/SaveChangesInterceptorTests.cs`（Docker，驗證 EF 鉤點）

### 8. Idempotency Key — 同一筆付款被觸發兩次怎辦？

```csharp
// src/Modules/Payment/Payment.Application/Commands/ProcessPaymentCommandHandler.cs
public async Task<Guid> Handle(ProcessPaymentCommand command, CancellationToken ct)
{
    var existing = await _repo.GetByIdempotencyKeyAsync(command.IdempotencyKey, ct);
    if (existing is not null)
        return existing.Id.Value;  // ← 同一個 key 找到了就直接回傳，不再扣款

    // 否則正常流程
    var payment = Payment.Initiate(...);
    ...
}
```

且 `IdempotencyKey` 在 DB 上有 **unique index**：

```csharp
// Payment.Infrastructure/Persistence/PaymentDbContext.cs
b.Property(p => p.IdempotencyKey).IsRequired().HasMaxLength(128);
b.HasIndex(p => p.IdempotencyKey).IsUnique();  // ← DB 層也擋
```

雙保險：應用層查到就 short-circuit；如果應用層因 race condition 沒查到，DB 也會拒
絕第二次插入。對應測試：`tests/Payment.Infrastructure.Tests/Persistence/EfPaymentRepositoryTests.cs`。

### 9. Redis 分散式鎖（防超賣）

100 個併發請求要扣 100 個庫存，怎麼不超賣？

```csharp
// src/Modules/Inventory/Inventory.Application/Commands/DeductInventoryCommandHandler.cs
foreach (var item in command.Items.OrderBy(i => i.ProductId))  // ← 排序避免死鎖
{
    var handle = await _lock.AcquireAsync($"stock:{item.ProductId}", ...);
    if (handle is null) { /* 取鎖失敗，回報 */ return false; }
    handles.Add(handle);
}

// 安全地扣
foreach (var item in ordered)
{
    var stock = await _repo.GetByProductAsync(...);
    _allocation.Allocate(stock, item.Quantity);  // 內部會檢查 Available >= quantity
}
```

**Redis 鎖的關鍵**：釋放時要用 Lua script 比對 token，避免誤刪別人的鎖：

```csharp
// src/Modules/Inventory/Inventory.Infrastructure/Lock/RedisLockAdapter.cs
private const string ReleaseScript = @"
    if redis.call('GET', KEYS[1]) == ARGV[1] then
        return redis.call('DEL', KEYS[1])
    else
        return 0
    end";
```

(若沒有 token 檢查，可能釋放的是另一個 client 因 TTL 過期重新取得的鎖。)

對應測試：
- `tests/Inventory.Application.Tests/SemaphoreLockConcurrencyTests.cs`（**200 個請求 vs 100 庫存，零超賣**）
- `tests/Inventory.Infrastructure.Tests/Lock/RedisLockAdapterTests.cs`（Docker：TTL、鎖釋放）

### 10. 認證：Keycloak / StubAuthHandler / FailShutHandler

```csharp
// src/Infrastructure/Infrastructure.Web/Auth/KeycloakAuthExtensions.cs
if (useStub)         // 測試：StubAuthHandler 永遠回傳已認證
    ...
else if (authority)  // 生產：真實 Keycloak JWT 驗證
    ...
else                 // 沒設定：FailShutHandler 全部拒絕 ← 安全預設！
    ...
```

⚠️ **重要設計**：沒設定 Keycloak 時 **預設拒絕**（不是允許）。這是 fail-shut 設計 —
忘記設定 IdP 時不會無聲無息變成公開 API。

對應測試：`tests/EndToEnd.Tests/AuthorizationTests.cs` — 證明沒開 stub 時 `/api/orders` 真的回 401。

### 11. Testcontainers — 用真實基礎設施跑整合測試

```csharp
// tests/Product.Infrastructure.Tests/Persistence/EfOrderRepositoryTests.cs
public sealed class EfOrderRepositoryTests : IAsyncLifetime
{
    private PostgreSqlContainer? _pg;

    public async ValueTask InitializeAsync()
    {
        if (!DockerProbe.IsAvailable) return;  // ← 沒 Docker 就跳過
        _pg = new PostgreSqlBuilder().Build();
        await _pg.StartAsync();  // ← 啟動真實的 PostgreSQL 容器
        ...
    }

    [DockerFact]  // 自訂屬性：DockerProbe 偵測，沒 Docker 就 Skip
    public async Task Add_then_get_round_trips_order_and_lines() { ... }
}
```

**為何重要？** Mock 出來的 DB 永遠不會發現「你寫的 EF 對應有 bug」。
Testcontainers 啟動一個真實 PostgreSQL，跑你的 EF Core code，發現真實 SQL 問題。

對應檔案：`tests/TestInfrastructure/Docker/DockerProbe.cs`（偵測邏輯）、`tests/TestInfrastructure/Docker/DockerFactAttribute.cs`（Skip 屬性）。

### 12. NetArchTest — 自動守護架構規則

```csharp
// tests/Architecture.Tests/DomainPurityTests.cs
[Fact]
public void Product_Domain_must_not_reference_EFCore_or_MediatR_or_AspNetCore()
{
    var result = Types.InAssembly(ModuleAssemblies.ProductDomain)
        .Should()
        .NotHaveDependencyOnAny(
            "Microsoft.EntityFrameworkCore",
            "MediatR",
            "Microsoft.AspNetCore")
        .GetResult();

    result.IsSuccessful.Should().BeTrue(...);
}
```

26 條規則涵蓋：
- Domain 純淨（不依賴框架）
- 模組間 Domain 不互相依賴
- Application 不能依賴自己模組的 Infrastructure（單向流動）
- Adapter 必須實作 Port
- Handler 必須以 `Handler` 結尾命名

CI 跑這些 → 任何違反都 fail。**不靠團隊紀律，靠工具守衛**。

---

## 六章節學習路徑

對應教程文件 `testcontainers-monolith-dotnet.md`。建議按順序讀對應的測試與程式碼：

### 第一章：Solution 骨架
- 28 個專案組成、層次依賴
- `Directory.Packages.props` 集中管理 NuGet 版本
- MediatR + ValidationBehavior + LoggingBehavior 管線
- **看這裡**：`src/SharedKernel/`、`tests/Architecture.Tests/`

### 第二章：商品模組 — Domain & CQRS
- Order Aggregate + Sealed Record Hierarchy（OrderStatus、OrderEvent）
- PlaceOrderCommand + SearchProductQuery
- EF Core / Redis / Elasticsearch / MinIO 五個 Adapter
- **看這裡**：`src/Modules/Product/`、`tests/Product.*.Tests/`

### 第三章：支付模組 — INotificationHandler & Outbox
- OrderCreatedHandler → ProcessPaymentCommand
- Idempotency Key（DB unique index + 應用層查詢）
- Vault 取 API Key → Stub Gateway 扣款 → MinIO 上傳收據
- **Outbox Pattern 完整實作**
- **看這裡**：`src/Modules/Payment/`、`tests/Payment.*.Tests/`

### 第四章：庫存模組 — 併發控制
- Stock Aggregate + Concurrency Token（樂觀鎖）
- PaymentCompletedHandler → DeductInventoryCommand
- Redis 分散式鎖（Lua 釋放腳本）+ SemaphoreSlim Fallback
- **看這裡**：`src/Modules/Inventory/`、`tests/Inventory.*.Tests/`

### 第五章：全鏈路整合 E2E
- ECommerceWebFactory（InMemory 模式，無需 Docker）
- Happy Path：POST /api/orders → Completed
- Saga 補償：庫存不足/Gateway 拒絕 的補償邏輯
- **看這裡**：`tests/EndToEnd.Tests/`

### 第六章：模組邊界 & 進階
- NetArchTest 26 條規則
- Reqnroll BDD Gherkin 場景
- GitHub Actions CI workflow
- **看這裡**：`tests/Architecture.Tests/`、`tests/Bdd.Tests/`、`.github/workflows/ci.yml`

---

## 實際執行 WebApi

### 最簡單：什麼都不裝，純啟動

```bash
dotnet run --project src/WebApi/ECommerce.WebApi --urls "http://localhost:5099"
```

- `/health` 回傳 `{"status":"ok"}`
- `/openapi/v1.json` 回傳 API schema
- `/api/orders` 會回 **401**（沒設定 Keycloak）

這是 **fail-shut** 設計的證明：沒設定認證 → 受保護 endpoint 全部拒絕。

### 進階：接真實 PostgreSQL + Redis + Keycloak

編輯 `src/WebApi/ECommerce.WebApi/appsettings.Development.json`：

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Database=ecommerce;Username=postgres;Password=password"
  },
  "Redis": { "Configuration": "localhost:6379" },
  "Elasticsearch": { "Uri": "http://localhost:9200" },
  "Minio": {
    "Endpoint": "localhost:9000",
    "AccessKey": "minioadmin",
    "SecretKey": "minioadmin"
  },
  "Vault": {
    "Address": "http://localhost:8200",
    "Token": "dev-token"
  },
  "Keycloak": {
    "Authority": "http://localhost:8080/realms/ecommerce",
    "Audience": "ecommerce-api"
  }
}
```

啟動容器（用 docker-compose 或單獨 docker run）。每個模組的 `Add*Infrastructure`
**只在對應的連線字串存在時** 才註冊 Adapter，所以可以漸進開啟。

---

## 測試金字塔

```
                      ╱╲
                     ╱  ╲           E2E + BDD (7)
                    ╱ 少 ╲          WebApplicationFactory 全鏈路
                   ╱──────╲
                  ╱        ╲        Integration (12)
                 ╱  中等    ╲       Testcontainers 真實基礎設施
                ╱──────────╲
               ╱            ╲       Unit (43) + Architecture (26)
              ╱    大量      ╲      純記憶體，毫秒級
             ╱────────────────╲
```

| 測試專案 | 測試數 | 速度 | 需要 Docker |
|---------|--------|------|-----------|
| `Architecture.Tests` | 26 | <100ms | ❌ |
| `Product.Domain.Tests` | 14 | <200ms | ❌ |
| `Product.Application.Tests` | 6 | <100ms | ❌ |
| `Payment.Domain.Tests` | 7 | <30ms | ❌ |
| `Payment.Application.Tests` | 5 | <100ms | ❌ |
| `Inventory.Domain.Tests` | 9 | <30ms | ❌ |
| `Inventory.Application.Tests` | 4 | <80ms | ❌ |
| `Product.Infrastructure.Tests` | 6 (5 skipped + 1 SaveChangesInterceptor) | ~容器啟動時間 | ✅ |
| `Payment.Infrastructure.Tests` | 4 | ~容器啟動時間 | ✅ |
| `Inventory.Infrastructure.Tests` | 2 | ~容器啟動時間 | ✅ |
| `EndToEnd.Tests` | 5 | <500ms | ❌ |
| `Bdd.Tests` | 2 | <500ms | ❌ |
| **總計** | **78 + 12 skipped** | | |

### 跑全部測試（會跳過 Docker 測試）

```bash
dotnet test
```

### 啟用 Docker 整合測試

```bash
# 確保 docker / podman 可連線
DOCKER_INTEGRATION_TESTS=1 dotnet test tests/Product.Infrastructure.Tests/
```

`DOCKER_INTEGRATION_TESTS=1` 是 opt-in 旗標 — 故意設定，避免本地誤跑長時間測試。

### 只跑某一層

```bash
# 純 Domain（最快）
dotnet test tests/Product.Domain.Tests/

# 架構守門員
dotnet test tests/Architecture.Tests/

# 整合 E2E
dotnet test tests/EndToEnd.Tests/

# BDD Gherkin
dotnet test tests/Bdd.Tests/
```

---

## 常見初學者誤區

### ❌ 誤區 1：「Domain 層直接用 EF Core Entity 就好啦」

```csharp
// 錯誤示範
public class Order  // 在 Product.Domain
{
    [Key] public Guid Id { get; set; }       // ← 框架污染
    [Required] public string Status { get; set; }
}
```

問題：Domain 模型不該認識 EF。應該 Domain 是純 POCO，由 Infrastructure 層的
`IEntityTypeConfiguration<Order>` 做對應。本專案的 `OrderConfiguration.cs`
是這個模式的範例。

### ❌ 誤區 2：「事件發出去就好，不用管收沒收到」

```csharp
// 錯誤示範
await db.SaveChangesAsync();
await publisher.Publish(new OrderCreatedEvent(...));  // ← 進程死了就丟了
```

解法：Outbox Pattern（見上文「核心概念 6」）。

### ❌ 誤區 3：「測試裡用 Mock DB 就好」

```csharp
// 錯誤示範
var ctx = new Mock<DbContext>();  // 永遠不會發現 EF 對應 bug
```

問題：Mock 出來的 DbContext 不會跑真實 SQL，EF mapping 的 bug 在生產環境才爆炸。

解法：Testcontainers 啟動真實 PostgreSQL，跑你的 code，看真實行為。**單元測試 Mock Port 可以，但 Adapter 的測試要 Testcontainers**。

### ❌ 誤區 4：「模組之間直接 call 對方的 Service」

```csharp
// 錯誤示範
public class OrderService
{
    public OrderService(PaymentService paymentService) { ... }  // ← 直接依賴
}
```

問題：模組耦合死了，未來拆服務或單獨部署都做不到。

解法：透過 **Integration Event**（INotification）廣播，模組間不直接依賴對方的 class。`Architecture.Tests/ModuleBoundaryTests.cs` 強制這條規則。

### ❌ 誤區 5：「鎖直接 lock(this) 就好」

```csharp
// 錯誤示範
lock (someObject) { stock.Deduct(quantity); }  // 多進程無效！
```

問題：`lock` 只在單一 .NET 進程內有效。多副本部署時各跑各的，照樣超賣。

解法：分散式鎖（Redis / etcd / ZooKeeper）。本專案的 `RedisLockAdapter` 是
範例 — 別忘了 release 用 Lua 比對 token 防誤刪。

### ❌ 誤區 6：「沒設定 Keycloak 就沒認證，反正測試環境」

```csharp
// 錯誤的「fallback」設計
if (no_auth_configured) AllowAll();  // ← 一忘記設定就上線，全公開
```

問題：忘記設定 IdP 比設定錯誤更危險 — 你以為有保護，其實沒有。

解法：**fail-shut**。沒設定 → 全部拒絕。本專案的 `FailShutHandler` 是範例。

### ❌ 誤區 7：「MediatR Notification handler 順序我可以靠註冊順序控制」

問題：MediatR 不保證跨 assembly 的 handler 順序。今天能跑，明天加個新 handler 就壞。

解法：把下游需要的資訊放進事件 payload。本專案的 `PaymentCompletedEvent.Lines` 是這個解法的範例 — 不靠 Inventory 比 Payment 先記下 snapshot，而是 Payment 把 Lines 直接傳給 Inventory。

---

## 專有名詞表

| 詞 | 中文 | 解釋 |
|----|------|------|
| **Aggregate Root** | 聚合根 | DDD 概念：一致性邊界內的「總管」物件，外界只能透過它操作內部 entity |
| **Adapter** | 適配器 | 實作 Port 介面、接外部系統的具體類別（如 `EfOrderRepository`） |
| **Bounded Context** | 限界上下文 | DDD：一個有清楚邊界的領域子模型（≈ 一個模組） |
| **CQRS** | — | Command Query Responsibility Segregation：讀寫分離 |
| **DDD** | 領域驅動設計 | Domain-Driven Design：用業務語言設計軟體 |
| **DI** | 依賴注入 | Dependency Injection：由容器提供物件依賴 |
| **EF Core** | — | Entity Framework Core：.NET 的 ORM |
| **Hexagonal Architecture** | 六角形架構 | 又稱 Ports & Adapters：Domain 在中心，Infrastructure 在外圍 |
| **Idempotency** | 冪等性 | 同一操作做 1 次跟 N 次結果相同 |
| **Integration Event** | 整合事件 | 模組對外宣布「我做了什麼」的事件 |
| **MediatR** | — | .NET 的 in-process mediator 套件，統一 Command/Query/Notification 管線 |
| **NetArchTest** | — | 用程式碼檢查架構規則的測試套件 |
| **Outbox Pattern** | 收件匣模式 | 事件先寫表，再非同步派送，保證 at-least-once |
| **Port** | 埠口 | Domain 層定義的抽象介面（如 `IOrderWriteRepository`） |
| **Saga** | — | 跨服務的長交易補償流程 |
| **Schema Isolation** | Schema 隔離 | 同一個 DB 不同 schema 分給不同模組（過渡期，未來可拆 DB） |
| **Testcontainers** | — | 在測試啟動真實 Docker 容器（PostgreSQL、Redis 等）的套件 |
| **Value Object** | 值物件 | 用值比較相等性的不可變物件（如 `Money`） |

---

## 延伸閱讀

- 教程原文：`testcontainers-monolith-dotnet.md`（中文，14 章節）
- DDD 經典：Vaughn Vernon 《Implementing Domain-Driven Design》
- Modular Monolith：Kamil Grzybek's blog（https://www.kamilgrzybek.com/blog/）
- Outbox Pattern：microservices.io/patterns/data/transactional-outbox.html
- MediatR：https://github.com/jbogard/MediatR
- Testcontainers for .NET：https://dotnet.testcontainers.org

---

## 改進路線圖（仍可深入）

| 項目 | 目前狀態 | 為何值得做 |
|------|---------|----------|
| 把 Outbox + Interceptor 也鋪到 Payment / Inventory | Product 已完整示範 | 三個模組對稱才能教學一致 |
| EF Core Migrations 取代 `EnsureCreatedAsync` | 測試用 EnsureCreated | 生產環境需要 migration |
| Vault Database Secret Engine + lease renewal | 只示範靜態 secret | 真實密鑰輪替 |
| `PaymentCompletedEvent.Lines` 帶 Currency | 單位幣別場景能跑 | 跨幣別場景會出錯 |
| MediatR 決定性 publisher | 用 payload 繞過 | 加新 handler 時的穩定性 |
| 清掉 `xUnit1051` 警告 | 15 個非阻塞警告 | 整潔度 |

---

## 一句話總結

> **這份程式碼把企業級 .NET 工程的好習慣全部串起來，可以執行、可以改、可以拆。
> 它不是 toy example — 每個檔案、每個測試、每條架構規則都有它的理由。**

慢慢看，試著違反一條規則，看 CI 怎麼罵你。那是最快的學習方法。
