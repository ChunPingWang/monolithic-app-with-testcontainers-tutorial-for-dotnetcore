# dot Net Core 單體應用 — Testcontainers 學習專案

> **這份程式碼在教四件事：**
>
> 1. **單體應用為什麼值得學** — 為什麼不該一開始就走微服務
> 2. **用 DDD 的概念切出 Bounded Context** — 三個團隊住一個屋簷下還能各做各的
> 3. **用 Event Bus 在 Bounded Context 之間傳訊** — 模組間不直接呼叫對方
> 4. **用 Testcontainers 寫真實基礎設施的測試** — 不再靠 Mock 自欺欺人
>
> 所有概念都對應到具體檔案與測試，可以 clone 下來跑、可以改、可以拆。

---

## 目錄

1. [為什麼學單體應用？](#為什麼學單體應用)
2. [DDD 的核心問題：如何切 Bounded Context？](#ddd-的核心問題如何切-bounded-context)
3. [這個專案的三個 Bounded Context](#這個專案的三個-bounded-context)
4. [Event Bus：為什麼模組間不直接呼叫對方？](#event-bus為什麼模組間不直接呼叫對方)
5. [應用程式設計圖（循序 / 類別 / ER）](#應用程式設計圖)
6. [Testcontainers：用真實基礎設施寫測試](#testcontainers用真實基礎設施寫測試)
7. [環境準備與 5 分鐘上手](#環境準備與-5-分鐘上手)
8. [專案目錄導覽](#專案目錄導覽)
9. [DDD 戰術設計實作對照](#ddd-戰術設計實作對照)
10. [測試金字塔](#測試金字塔)
11. [常見初學者誤區](#常見初學者誤區)
12. [專有名詞表](#專有名詞表)

---

## 為什麼學單體應用？

> 「微服務」是 2014 年之後的流行詞，但 **單體應用沒有過時** — 它是大部分公司
> 真正適合的起點。

### 微服務的真實成本

一個典型的微服務系統需要：

- **分散式追蹤**（OpenTelemetry / Jaeger）
- **服務發現**（Consul / Eureka）
- **API Gateway**（Kong / Envoy）
- **訊息中介者**（Kafka / RabbitMQ）
- **跨服務認證**（mTLS、SPIFFE）
- **分散式交易補償**（Saga）
- **每個服務各自的 CI/CD pipeline**
- **多個資料庫的備份與監控**

**這些都不是業務邏輯**。是運維稅。一個 5 人團隊每天花一半時間維護它，就不要再
寫產品了。

### 模組化單體：先別跨機器，先把界線畫好

**Modular Monolith** 的主張：

```
✅ 一個部署單元（一隻 .exe / 一個容器）
✅ 一個資料庫（schema 分開即可）
✅ 一個 CI/CD pipeline
✅ 進程內事件傳遞（無網路、無序列化失敗、無 broker）

但是：
✅ 每個模組各自完整（Domain / Application / Infrastructure）
✅ 模組之間不直接呼叫對方的 class
✅ 模組之間只透過「公開契約」（Integration Event）對話
✅ 跨模組依賴由 NetArchTest 強制檢查
```

**好處**：
- **如果未來真的需要拆**，模組界線已經畫好，把某個模組搬出去變微服務 → 改的是
  Adapter，不是 Domain
- **如果不需要拆**（事實上大部分公司都不需要），不用付運維稅

> 這個專案就是這個哲學的範例。可以執行、可以測、可以證明：**模組界線比部署
> 邊界更值得投資**。

---

## DDD 的核心問題：如何切 Bounded Context？

### Bounded Context 是什麼？

**Bounded Context（限界上下文）** 是 DDD 的核心概念。它是一個「領域語言一致的
範圍」。在這個範圍裡：

- 同一個詞 → 同一個意思
- 同一個概念 → 同一個 class

**跨越這個範圍時**，同樣的詞可能代表完全不同的東西。例：

| 詞 | 商品 BC | 支付 BC | 庫存 BC |
|----|---------|---------|---------|
| **Order** | 一個訂單聚合根，有狀態流轉 | 「Order 引用」(`OrderRef`)，只是個 ID | 「OrderId」，用來查要扣什麼 |
| **Product** | 完整的 Product 實體 | 不存在（payment 不認識 product） | 一個 `ProductRef`（庫存 SKU 的關聯 ID） |
| **Amount** | `Money(Amount, Currency)` 商品金額 | `Money(Amount, Currency)` 支付金額 | 不存在 |

**同一個「Order」字眼，在三個 BC 裡是三個不同的 class**：

```csharp
// src/Modules/Product/Product.Domain/Model/Order.cs
public sealed class Order : IAggregateRoot   // 完整聚合根，有 Lines + Status
{
    public OrderId Id { get; private set; }
    public OrderStatus Status { get; private set; }
    ...
}

// src/Modules/Payment/Payment.Domain/Model/PaymentIds.cs
public readonly record struct OrderRef(Guid Value);   // 只是個 ID

// src/Modules/Inventory/Inventory.Domain/Model/StockIds.cs
public readonly record struct ProductRef(Guid Value); // 連名字都不一樣
```

**這是 DDD 的關鍵領悟**：每個 BC 用自己最舒服的名字稱呼跨越邊界的東西。不要強迫
所有模組共用一個「全公司通用 Order class」。

### 如何識別 Bounded Context？

不是憑直覺。問這三個問題：

**1. 業務語言會在哪裡轉變？**

- 在訂單模組裡，`Order.MarkPaid()` 是個有意義的動作。
- 在支付模組裡，沒有「mark order paid」這個動作 — 只有「process payment for order ref」。
- 不同的動詞 → 不同的 BC。

**2. 不同的人負責不同的部分嗎？**

- 商品模組可能由「電商團隊」維護
- 支付模組可能由「金流團隊」維護（甚至公司外的服務商）
- 庫存模組可能由「物流團隊」維護
- 不同團隊 → 不同 BC。

**3. 改動的節奏不同嗎？**

- 新增促銷活動 → 改商品模組
- 接新的支付通道 → 改支付模組
- 倉庫遷移 → 改庫存模組
- 改動原因不同 → 不同 BC。

> 規則：**找變化的軸線。把每條軸線各自切成一個 BC**。這就是 Conway's Law 的
> 應用 — 軟體結構應該反映組織結構。

---

## 這個專案的三個 Bounded Context

```
┌────────────────────────────────────────────────────────────────────┐
│                     單體應用（一個 .NET 進程）                       │
│                                                                    │
│  ┌──────────────┐         ┌──────────────┐         ┌────────────┐ │
│  │ 商品 BC      │         │ 支付 BC      │         │ 庫存 BC    │ │
│  │ Product      │         │ Payment      │         │ Inventory  │ │
│  │              │         │              │         │            │ │
│  │ - Order      │         │ - Payment    │         │ - Stock    │ │
│  │ - Product    │         │ - Idempot.   │         │ - Stock    │ │
│  │ - OrderStatus│         │ - Receipt    │         │   Level    │ │
│  │ 狀態流轉      │         │ 冪等扣款      │         │ 並發保護    │ │
│  └──────┬───────┘         └──────┬───────┘         └─────┬──────┘ │
│         │                        │                        │       │
│         │                        │                        │       │
│         └──── Event Bus（MediatR INotification）──────────┘       │
│              ↑                                                    │
│              這條線是模組唯一的對話管道                              │
│                                                                    │
│  ┌────────────────────────────────────────────────────────────────┐│
│  │           共用基礎設施（在 schema 分隔的同一個資料庫）           ││
│  │  PostgreSQL  │  Redis  │  Elasticsearch  │  MinIO  │  Vault  ││
│  └────────────────────────────────────────────────────────────────┘│
└────────────────────────────────────────────────────────────────────┘
```

### 商品 BC — `src/Modules/Product/`

**核心模型**：`Order` 聚合根、`Product` 實體、`OrderStatus`（密封 record 階層）

**負責**：
- 接受下單請求
- 維護訂單狀態機（Created → Paid → Completed）
- 商品搜尋（Elasticsearch）
- 商品圖片儲存（MinIO）

**關鍵設計**：
- 訂單狀態用 **sealed record 階層**：`OrderStatus.Created` / `Paid` / `Completed` / `Cancelled` / `Refunded`
- 狀態流轉由 Aggregate 保護：`MarkPaid()` 只在 `Created` 狀態下合法

### 支付 BC — `src/Modules/Payment/`

**核心模型**：`Payment` 聚合根、`IdempotencyKey` 值物件、`PaymentStatus`

**負責**：
- 接收 `OrderCreatedEvent`，發起付款
- 從 Vault 取得第三方支付 API Key
- 透過 `IPaymentGateway` 扣款
- 上傳付款憑證到 MinIO
- **冪等性保護**：同一個 `IdempotencyKey` 重試不會扣兩次款

**關鍵設計**：
- 支付 BC **不認識 `Order`** — 只有 `OrderRef(Guid)`
- 透過 **Outbox Pattern** 確保「扣款成功 + 事件發出」原子性

### 庫存 BC — `src/Modules/Inventory/`

**核心模型**：`Stock` 聚合根、`StockLevel` 值物件、`StockAllocationService`

**負責**：
- 接收 `PaymentCompletedEvent`，扣減庫存
- 處理併發扣庫存的競爭
- 庫存不足時發送 `InventoryDeductionFailedEvent`

**關鍵設計**：
- 庫存 BC **不認識 `Order`、也不認識 `Product`** — 只有 `ProductRef(Guid)`
- 用 **Redis 分散式鎖**（Lua 釋放腳本）保護扣庫存原子性
- `Stock` 有 EF Core 樂觀鎖（`RowVersion`）作為第二道保險

### 三個 BC 對「訂單」的不同視角

```csharp
// 商品 BC 的視角：完整的訂單
public sealed class Order : IAggregateRoot
{
    public OrderId Id { get; }
    public BuyerId BuyerId { get; }
    public OrderStatus Status { get; }
    public Money TotalAmount { get; }
    public IReadOnlyList<OrderLine> Lines { get; }
    // 完整行為：Create / MarkPaid / Complete / Cancel / Refund
}

// 支付 BC 的視角：只是一個 ID + 金額
public readonly record struct OrderRef(Guid Value);
public sealed class Payment { public OrderRef OrderId { get; } ... }

// 庫存 BC 的視角：訂單根本不存在
//（庫存只認 ProductRef，不認 Order）
public readonly record struct ProductRef(Guid Value);
```

**重點**：每個 BC 都對訂單有 **它自己的理解** — 完全不需要共用一個「全公司通用」
的 Order class。**這正是 DDD 的價值**。

---

## Event Bus：為什麼模組間不直接呼叫對方？

### 反例：模組直接依賴

```csharp
// ❌ 錯誤示範
public class PlaceOrderCommandHandler
{
    private readonly PaymentService _payment;  // ← 直接依賴 Payment 模組
    private readonly InventoryService _inventory;  // ← 直接依賴 Inventory 模組

    public async Task Handle(PlaceOrderCommand cmd)
    {
        await _payment.ProcessAsync(...);
        await _inventory.DeductAsync(...);
    }
}
```

問題：
1. **編譯耦合**：改 Payment 的簽名，Product 也要改
2. **沒有未來**：想把 Payment 拆成微服務？所有 Product 端的呼叫都要重寫
3. **測試地獄**：要測 Order 流程，得 mock 三個服務的介面
4. **單元混淆**：Product 為什麼要知道「庫存扣減的細節」？

### 正解：Event Bus（進程內事件）

```csharp
// ✅ Product 模組
public sealed class PlaceOrderCommandHandler : IRequestHandler<PlaceOrderCommand, Guid>
{
    public async Task<Guid> Handle(PlaceOrderCommand cmd, CancellationToken ct)
    {
        var order = Order.Create(...);                    // 1. 業務動作
        await _orderRepo.SaveChangesAsync(ct);            // 2. 儲存
        await _outboxDispatcher.DispatchPendingAsync(ct); // 3. 派送事件（不知道誰會收）
        return order.Id.Value;
    }
}

// ✅ Payment 模組
public sealed class OrderCreatedHandler : INotificationHandler<OrderCreatedEvent>
{
    public async Task Handle(OrderCreatedEvent notification, CancellationToken ct)
    {
        // Payment 自己決定收到 OrderCreatedEvent 要做什麼
        await _sender.Send(new ProcessPaymentCommand(...), ct);
    }
}
```

Product 不知道有 Payment 存在。Payment 不知道有 Product 存在。它們只認識
`OrderCreatedEvent` 這個 **共用契約**（定義在 `SharedKernel.Contracts`）。

### MediatR 是 in-process 的事件總線

本專案用 **MediatR** 當事件總線：

| MediatR 概念 | 用途 | 一對 | 範例 |
|-------------|------|------|------|
| `IRequest<T>` | Command / Query | 一對一 | `PlaceOrderCommand` |
| `INotification` | Event | 一對多廣播 | `OrderCreatedEvent` |
| `IRequestHandler<T,R>` | Command/Query 處理器 | 1 個 | `PlaceOrderCommandHandler` |
| `INotificationHandler<T>` | Event 訂閱者 | N 個 | `OrderCreatedHandler`（Payment 一個、Inventory 一個） |
| `ISender.Send()` | 派送 Command/Query | 等回應 | `await _sender.Send(...)` |
| `IPublisher.Publish()` | 廣播 Event | 等所有訂閱者完成 | `await _publisher.Publish(...)` |

### 模組訂閱事件的範例

```
OrderCreatedEvent 被發送
   │
   ├──→ Payment.OrderCreatedHandler     （觸發付款）
   │        │
   │        └─→ ProcessPaymentCommand → 扣款成功 → 發送 PaymentCompletedEvent
   │
   └──→ Inventory.OrderCreatedHandler   （可訂閱也可不訂閱）
```

```
PaymentCompletedEvent 被發送
   │
   └──→ Inventory.PaymentCompletedHandler   （扣庫存）
            │
            └─→ DeductInventoryCommand → 扣減成功 → 發送 InventoryDeductedEvent

InventoryDeductedEvent 被發送
   │
   └──→ Product.InventoryDeductedHandler   （完成訂單）
            │
            └─→ order.MarkPaid() → order.Complete()
```

**每個模組只認識自己的事件 + 從 SharedKernel 來的事件契約**。完全沒有跨模組
的 class 引用。

### 進階：Outbox Pattern 確保事件不丟

直接 `_publisher.Publish(evt)` 有個風險：

```csharp
await _repo.SaveChangesAsync(ct);            // 寫資料庫
await _publisher.Publish(evt, ct);           // ← 如果這之前進程崩潰，事件永遠丟了！
```

**Outbox Pattern** 的解法：

```csharp
// 1. 事件先寫到 outbox 表（與業務狀態同交易）
_outbox.Enqueue(eventType, payload);
await _repo.SaveChangesAsync(ct);  // ← 業務狀態 + outbox row 一起 commit OR 一起 rollback

// 2. 派送：讀 outbox 表，發出 MediatR 事件，標記 ProcessedAt
await _dispatcher.DispatchPendingAsync(ct);

// 3. 安全網：背景 OutboxProcessor 每 5 秒掃一次，重發未派送的 row
```

更進一步，本專案用 **EF Core SaveChangesInterceptor** 把 outbox 寫入自動化 —
Handler 連 `_outbox.Enqueue` 都不用呼叫，Aggregate 加入 Domain Event 就會被
攔截、轉成 Integration Event、寫入 outbox：

```csharp
// Handler 變得超乾淨
var order = Order.Create(...);                    // 內部 _domainEvents.Add(OrderCreated)
await _orderRepo.SaveChangesAsync(ct);            // ← Interceptor 自動寫 outbox
await _outboxDispatcher.DispatchPendingAsync(ct); // ← 派送
```

對應檔案：
- 攔截器：`src/Modules/Product/Product.Infrastructure/Persistence/DomainEventDispatchInterceptor.cs`
- 收集器：`src/SharedKernel/SharedKernel.Contracts/Events/DomainEventCollector.cs`
- 對應策略：`src/Modules/Product/Product.Application/EventMappers/OrderDomainEventMapper.cs`

---

## 應用程式設計圖

> 下面三張圖把前面講的概念變成可一眼看懂的視覺結構。GitHub 原生支援 Mermaid，
> 直接在網頁上會自動 render。

### 1. 循序圖 — Happy Path 下單流程

從 `POST /api/orders` 到三個 BC 接力完成訂單，**事件鏈一路傳遞，HTTP 回應時整條鏈已完成**。

```mermaid
sequenceDiagram
    autonumber
    actor Buyer as 買家
    participant API as WebApi
    participant ProdH as Product<br/>PlaceOrderHandler
    participant ProdDB as Product DB<br/>(orders+outbox)
    participant Bus as MediatR<br/>Event Bus
    participant PayH as Payment<br/>OrderCreatedHandler
    participant PayCmd as ProcessPayment<br/>Handler
    participant Vault
    participant Gateway as StubGateway
    participant MinIO
    participant PayDB as Payment DB<br/>(payments+outbox)
    participant InvH as Inventory<br/>PaymentCompletedHandler
    participant InvCmd as DeductInventory<br/>Handler
    participant Redis as Redis Lock
    participant InvDB as Inventory DB<br/>(stocks)
    participant ProdInvH as Product<br/>InventoryDeductedHandler

    Buyer->>API: POST /api/orders (JWT)
    API->>ProdH: PlaceOrderCommand
    ProdH->>ProdH: Order.Create()<br/>raises OrderCreated 領域事件
    ProdH->>ProdDB: SaveChanges<br/>(Interceptor 同交易寫 outbox row)
    ProdH->>Bus: DispatchPendingAsync<br/>→ Publish OrderCreatedEvent

    Bus->>PayH: 訂閱通知
    PayH->>PayCmd: ProcessPaymentCommand<br/>(idempotency key)
    PayCmd->>Vault: GetSecret(api-key)
    Vault-->>PayCmd: API Key
    PayCmd->>Gateway: Charge
    Gateway-->>PayCmd: Success(provider_ref)
    PayCmd->>MinIO: UploadReceipt
    PayCmd->>PayCmd: payment.MarkSucceeded()
    PayCmd->>PayDB: SaveChanges<br/>(同交易寫 outbox row)
    PayCmd->>Bus: DispatchPendingAsync<br/>→ Publish PaymentCompletedEvent

    Bus->>InvH: 訂閱通知
    InvH->>InvCmd: DeductInventoryCommand
    InvCmd->>Redis: AcquireAsync("stock:{productId}")
    Redis-->>InvCmd: Lock Handle (token)
    InvCmd->>InvDB: GetByProduct + Allocate
    InvCmd->>InvDB: SaveChanges (RowVersion check)
    InvCmd->>Redis: Lua Release(token)
    InvCmd->>Bus: Publish InventoryDeductedEvent

    Bus->>ProdInvH: 訂閱通知
    ProdInvH->>ProdH: order.MarkPaid() +<br/>order.Complete()
    ProdInvH->>ProdDB: SaveChanges
    API-->>Buyer: 201 Created { orderId }
```

**關鍵設計細節**：
- 步驟 4、14：`SaveChanges` 觸發 `DomainEventDispatchInterceptor`，把領域事件
  寫進 outbox row — 業務資料 + outbox 行 **同一個交易** commit。
- 步驟 5、15：`DispatchPendingAsync` 同步派送，讓 in-process 訂閱者立刻收到
  → HTTP 回應前整條事件鏈已完成。
- 步驟 17：Redis 鎖只擋同一個 productId 的併發；不同商品平行扣。
- 步驟 18：EF Core `RowVersion` 樂觀鎖 — 萬一兩個進程同時拿到同一個鎖（不該發生
  但保險），DB 也會擋下重複更新。

---

### 2. 類別圖 — DDD 戰術設計

三個 BC 各自的聚合根、Value Object、Domain Event 與 Integration Event 對應關係。

```mermaid
classDiagram
    direction LR

    class IAggregateRoot {
        <<interface>>
        +DomainEvents: IReadOnlyList~IDomainEvent~
        +ClearDomainEvents()
    }
    class IDomainEvent {
        <<interface>>
        +OccurredOn: DateTime
    }
    class IntegrationEvent {
        <<abstract>>
        +EventId: Guid
        +OccurredOn: DateTime
    }
    class Money {
        <<value object>>
        +Amount: decimal
        +Currency: string
    }

    %% ── Product BC ────────────────────
    class Order {
        +Id: OrderId
        +BuyerId: BuyerId
        +Status: OrderStatus
        +TotalAmount: Money
        +Lines: IReadOnlyList~OrderLine~
        +Create(buyerId, lines) Order$
        +MarkPaid(paymentId)
        +Complete()
        +Cancel(reason)
    }
    class OrderLine {
        <<value object>>
        +ProductId: ProductId
        +Quantity: int
        +UnitPrice: Money
    }
    class OrderStatus {
        <<sealed record>>
        Created
        Paid
        Completed
        Cancelled
        Refunded
    }
    class ProductEntity {
        +Id: ProductId
        +Sku: string
        +Name: string
        +Price: Money
        +Create(sku, name, price) Product$
    }
    class OrderEvent {
        <<sealed domain event>>
        OrderCreated
        OrderPaid
        OrderCompleted
        OrderCancelled
    }
    class OrderCreatedEvent {
        +OrderId: Guid
        +BuyerId: Guid
        +TotalAmount: decimal
        +Currency: string
        +Lines: List~OrderLineItem~
    }

    %% ── Payment BC ────────────────────
    class Payment {
        +Id: PaymentId
        +OrderId: OrderRef
        +Amount: Money
        +IdempotencyKey: string
        +Status: PaymentStatus
        +Initiate(orderRef, amount, key) Payment$
        +MarkSucceeded(receiptKey)
        +MarkFailed(reason)
    }
    class PaymentStatus {
        <<sealed record>>
        Pending
        Succeeded
        Failed
    }
    class PaymentCompletedEvent {
        +OrderId: Guid
        +PaymentId: Guid
        +Amount: decimal
        +ReceiptUrl: string
        +Lines: List~OrderLineItem~
    }

    %% ── Inventory BC ──────────────────
    class Stock {
        +Id: StockId
        +ProductId: ProductRef
        +Available: int
        +Reserved: int
        +RowVersion: byte[]
        +Open(productRef, init) Stock$
        +Deduct(qty)
        +Reserve(qty)
        +Replenish(qty)
    }
    class InventoryDeductedEvent {
        +OrderId: Guid
        +PaymentId: Guid
        +Items: List~DeductedItem~
    }

    Order ..|> IAggregateRoot
    Payment ..|> IAggregateRoot
    Stock ..|> IAggregateRoot

    OrderEvent ..|> IDomainEvent
    OrderCreatedEvent --|> IntegrationEvent
    PaymentCompletedEvent --|> IntegrationEvent
    InventoryDeductedEvent --|> IntegrationEvent

    Order o-- "1..n" OrderLine
    Order *-- "1" OrderStatus
    Order o-- "1" Money : TotalAmount
    OrderLine o-- "1" Money : UnitPrice
    ProductEntity o-- "1" Money : Price
    Payment *-- "1" PaymentStatus
    Payment o-- "1" Money : Amount

    Order ..> OrderEvent : raises
    OrderEvent ..> OrderCreatedEvent : mapped to via\nOrderDomainEventMapper
```

**讀圖重點**：
- `Order`、`Payment`、`Stock` 都實作 `IAggregateRoot` — 都是各 BC 的一致性邊界
- `OrderStatus` / `PaymentStatus` 是 **sealed record 階層**（密封代數型別），
  狀態機由 compile-time 強制窮舉
- `OrderEvent`（內部 Domain Event）跟 `OrderCreatedEvent`（對外 Integration
  Event）是 **兩件不同的事**，由 `OrderDomainEventMapper` 翻譯
- Payment BC 用 `OrderRef`、Inventory BC 用 `ProductRef` — 兩個 BC 都不直接
  認識另一 BC 的完整模型，只認 ID

---

### 3. ER Diagram — 資料庫 Schema 隔離

三個 BC 共用一個 PostgreSQL 實例，**用 schema 而非 database 分隔**。每個 schema
的 migration history 各自獨立。

```mermaid
erDiagram
    %% ════ product schema ═══════════════════════════════
    ORDERS {
        uuid id PK
        uuid buyer_id
        varchar status_type "Created/Paid/Completed/..."
        timestamp status_at
        uuid payment_id "nullable，狀態=Paid 時填"
        varchar status_reason "nullable，Cancel/Refund 用"
        decimal total_amount "18,2 - Money 拆出"
        varchar total_currency "3 - Money 拆出"
    }
    ORDER_LINES {
        uuid OrderId PK,FK
        int LineNumber PK
        uuid ProductId
        int Quantity
        decimal unit_price_amount "18,2"
        varchar unit_price_currency "3"
    }
    PRODUCTS {
        uuid id PK
        varchar sku UK "unique index"
        varchar name
        varchar description
        varchar image_object_key "nullable"
        decimal price_amount "18,2"
        varchar price_currency "3"
    }
    PRODUCT_OUTBOX_MESSAGES {
        uuid id PK
        varchar event_type "256"
        text payload "JSON"
        timestamp created_at
        timestamp processed_at "nullable，indexed"
        int attempts
        text last_error "nullable"
    }

    %% ════ payment schema ═══════════════════════════════
    PAYMENTS {
        uuid id PK
        uuid order_id "OrderRef，無 FK 跨 schema"
        varchar idempotency_key UK "unique index"
        varchar status_type "Pending/Succeeded/Failed"
        timestamp status_at
        varchar status_reason "nullable"
        varchar receipt_object_key "nullable，MinIO key"
        decimal amount_value "18,2"
        varchar amount_currency "3"
    }
    PAYMENT_OUTBOX_MESSAGES {
        uuid id PK
        varchar event_type
        text payload
        timestamp created_at
        timestamp processed_at "nullable，indexed"
        int attempts
        text last_error "nullable"
    }

    %% ════ inventory schema ═══════════════════════════════
    STOCKS {
        uuid id PK
        uuid product_id UK "unique，ProductRef"
        int available
        int reserved
        bytea row_version "EF concurrency token"
    }

    ORDERS ||--|{ ORDER_LINES : "owns"
```

**Schema 隔離的關鍵設計**：

| 設計 | 為何 |
|------|------|
| **每個 BC 一個 schema**（`product` / `payment` / `inventory`） | 各 BC 的 EF migration 互不干擾 |
| **跨 schema 沒有 FK** | `PAYMENTS.order_id` 只是 OrderRef 而不是 FK — 未來把 Payment 拆出去成微服務時，跨服務本來就不能有 FK |
| **每個 BC 自己的 outbox 表** | `PRODUCT_OUTBOX_MESSAGES`、`PAYMENT_OUTBOX_MESSAGES` 各自獨立 — 每個 BC 的事件派送獨立失敗、獨立重試 |
| **Money 拆成兩欄**（amount + currency） | EF Core 的 `OwnsOne` 對應，**幣別不能丟** |
| **STOCKS.row_version** | EF 樂觀鎖 — Redis 鎖是第一道防線，DB 是第二道 |
| **PAYMENTS.idempotency_key unique** | 應用層查到就回傳；萬一 race condition 漏網，DB 也擋 |

> **未來拆微服務的路徑**：今天的 schema 邊界就是明天的服務邊界。把 `payment`
> schema 搬到獨立的 PostgreSQL 實例 → 改 `appsettings` 連線字串 → Payment 模組
> 變獨立服務 — Domain 程式碼一行不用改。

---

## Testcontainers：用真實基礎設施寫測試

### 為什麼不用 Mock？

```csharp
// ❌ Mock 出來的 DbContext 永遠不會跑 SQL
var ctx = new Mock<ProductDbContext>();
ctx.Setup(c => c.Orders.AddAsync(...));
// 測試通過 → 上線炸鍋（因為 EF 對應 bug 在 mock 下不會浮現）
```

**Mock 的本質**：它假設你寫的程式碼是對的。對於 **Domain 層**這沒問題（業務邏輯
本來就應該脫離 I/O 來驗證）。但對於 **Infrastructure 層**，Mock 是自欺欺人：

| 你想驗證的 | Mock 能驗證？ | 真實基礎設施能驗證？ |
|-----------|------------|-------------------|
| EF Core mapping 寫得對 | ❌ | ✅ |
| Redis Lua release script 邏輯正確 | ❌ | ✅ |
| Postgres unique index 真的擋住重複插入 | ❌ | ✅ |
| 容器啟動順序的 race condition | ❌ | ✅ |
| connection string 解析 | ❌ | ✅ |

### Testcontainers 是什麼？

**Testcontainers** 是一個 .NET 套件，在測試生命週期裡啟動真實的 Docker 容器：

```csharp
// tests/Product.Infrastructure.Tests/Persistence/EfOrderRepositoryTests.cs
public sealed class EfOrderRepositoryTests : IAsyncLifetime
{
    private PostgreSqlContainer? _pg;
    private ProductDbContext? _db;

    public async ValueTask InitializeAsync()
    {
        _pg = new PostgreSqlBuilder().Build();    // 1. 啟動 PostgreSQL 容器
        await _pg.StartAsync();
        _db = new ProductDbContext(...);
        await _db.Database.EnsureCreatedAsync();   // 2. 建 schema
    }

    public async ValueTask DisposeAsync()
    {
        await _db!.DisposeAsync();
        await _pg!.DisposeAsync();                 // 3. 測試結束銷毀容器
    }

    [DockerFact]
    public async Task Add_then_get_round_trips_order_and_lines()
    {
        // 跑真實 SQL！
        var repo = new EfOrderRepository(_db!);
        await repo.AddAsync(order);
        await repo.SaveChangesAsync();
        // ... 驗證真的寫進去了
    }
}
```

### 本專案的 Testcontainers 模式

#### 模式 1：DockerProbe — 偵測 Docker 是否可用

```csharp
// tests/TestInfrastructure/Docker/DockerProbe.cs
public static class DockerProbe
{
    public static bool IsAvailable => _available.Value;
    public const string SkipReason = "Container integration tests are opt-in. " +
        "Set DOCKER_INTEGRATION_TESTS=1 (and ensure Docker/Podman + network access).";

    private static bool Probe()
    {
        var optIn = Environment.GetEnvironmentVariable("DOCKER_INTEGRATION_TESTS");
        if (optIn is not "1" and not "true" and not "TRUE") return false;
        // 真正去探 Docker socket
        return ProbeUnixSocket() || ProbeWindowsPipe();
    }
}
```

**為什麼要 opt-in？** Testcontainers 第一次啟動會去 pull `testcontainers/ryuk`
（資源清理 sidecar），可能要幾分鐘。本地開發時你不會想每次跑測試都等這個。
所以預設 skip，需要時用 `DOCKER_INTEGRATION_TESTS=1` 啟用。

#### 模式 2：DockerFactAttribute — 條件式 Skip

```csharp
// tests/TestInfrastructure/Docker/DockerFactAttribute.cs
public sealed class DockerFactAttribute : Xunit.FactAttribute
{
    public DockerFactAttribute()
    {
        if (!DockerProbe.IsAvailable)
            Skip = DockerProbe.SkipReason;
    }
}
```

整個專案的 Testcontainers 測試都用 `[DockerFact]` 而不是 `[Fact]`。沒 Docker
時 xUnit 直接 mark Skipped，不會浪費時間嘗試啟動容器。

#### 模式 3：IAsyncLifetime — 每個測試類別獨立容器

xUnit v3 的 `IAsyncLifetime` 在「測試類別實例化前」呼叫 `InitializeAsync`，
在「實例銷毀時」呼叫 `DisposeAsync`。容器啟動是慢操作（~3 秒），所以一個測試
類別共用一個容器，類別內所有測試共享，類別之間獨立。

#### 模式 4：對稱的 InMemory Fake — 本地開發不需要 Docker

對應每個 Port，有兩種實作：

```
ICachePort                    （Domain 層的介面）
   ├──→ RedisCacheAdapter      （真實實作，正式環境 + Testcontainers）
   └──→ InMemoryCacheAdapter   （測試用，純 Dictionary）
```

```csharp
// tests/TestInfrastructure/Fakes/Products/InMemoryCacheAdapter.cs
public sealed class InMemoryCacheAdapter : ICachePort
{
    private readonly ConcurrentDictionary<string, string> _store = new();
    public Task<T?> GetAsync<T>(string key, ...) where T : class => ...;
    public Task SetAsync<T>(string key, T value, ...) where T : class => ...;
    public Task RemoveAsync(string key, ...) => ...;
}
```

**測試金字塔分工**：
- **Domain / Application 層的測試** → 用 InMemory Fake（毫秒級）
- **Infrastructure 層的測試** → 用 Testcontainers（驗證真實 SQL / Redis 命令）
- **E2E 測試** → 用 InMemory Fake 跑全鏈路（快、可在 CI 跑、不需要 Docker）

#### 模式 5：WebApplicationFactory + InMemory 全鏈路

```csharp
// tests/EndToEnd.Tests/Fixtures/ECommerceWebFactory.cs
public sealed class ECommerceWebFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureTestServices(services =>
        {
            // 把所有 Outbound Port 換成 InMemory Fake
            services.RemoveAll<IProductWriteRepository>();
            services.AddSingleton<IProductWriteRepository>(Products);
            services.RemoveAll<IPaymentWriteRepository>();
            services.AddSingleton<IPaymentWriteRepository>(Payments);
            // ... 包含 Outbox 與 Dispatcher
        });
    }
}
```

E2E 測試直接呼叫 `POST /api/orders` HTTP endpoint → 走完 Product → Payment → Inventory →
回到 Product 的完整事件鏈 → 訂單狀態變成 `Completed`。**沒有任何 Docker**。

#### 模式 6：Testcontainers 整合測試的 OutboxCrashRecovery

證明 Outbox Pattern 真的能撐住崩潰：

```csharp
// tests/Payment.Infrastructure.Tests/Persistence/OutboxCrashRecoveryTests.cs
[DockerFact]
public async Task Failed_publish_keeps_row_unprocessed_so_next_cycle_retries()
{
    var publisher = Substitute.For<IPublisher>();
    var callCount = 0;
    publisher
        .When(p => p.Publish(Arg.Any<INotification>(), ...))
        .Do(_ =>
        {
            callCount++;
            if (callCount == 1) throw new InvalidOperationException("transient broker outage");
        });

    outbox.Enqueue(new PaymentCompletedEvent(...));
    await _db.SaveChangesAsync();        // 寫入真實 PG

    await dispatcher.DispatchPendingAsync();  // 第一次：publish 失敗
    // 用 fresh DbContext 驗證 row 還在
    rowAfterFail.ProcessedAt.Should().BeNull();
    rowAfterFail.Attempts.Should().Be(1);

    await dispatcher.DispatchPendingAsync();  // 第二次：publish 成功
    rowAfterRecover.ProcessedAt.Should().NotBeNull();
}
```

這個測試 **必須** 用真實 PostgreSQL — Mock 的 DbContext 不會展現「row 真的還在」
這個關鍵行為。

#### 模式 7：Contract Test — 同一套契約守 Fake 與 Real 不分裂

> 「我的測試在 InMemory 跑都過，上線後才發現 EF 行為不一樣」 — 這是測試替身最
> 致命的陷阱。**Contract Test** 用「同一份測試碼跑兩種實作」來消除這個風險。

每個 Outbound Port 有一個 **抽象 contract 基底**：

```csharp
// tests/TestInfrastructure/Contracts/OrderWriteRepositoryContract.cs
public abstract class OrderWriteRepositoryContract : PortContractBase
{
    protected abstract Task<IOrderWriteRepository> CreateRepositoryAsync();

    [Fact]
    public async Task Round_trip_preserves_all_OrderLines_with_their_Money_amounts()
    {
        EnsureRunnable();
        var repo = await CreateRepositoryAsync();
        var order = BuildOrder(quantity: 3, unitPrice: 25.50m, currency: "TWD");

        await repo.AddAsync(order);
        await repo.SaveChangesAsync();

        var loaded = await repo.GetAsync(order.Id);
        loaded!.Lines[0].UnitPrice.Should().Be(new Money(25.50m, "TWD"),
            "Money's Amount AND Currency must both survive the round trip — " +
            "dropping currency is the classic 'tests pass, prod corrupts data' bug");
    }
    // ... 6 個 [Fact] 涵蓋 GetByUnknownId / Status / Lines / Money / SaveChanges 冪等性
}
```

兩種 Adapter 各繼承一次：

```csharp
// tests/Product.Application.Tests/Contracts/InMemoryOrderRepositoryContractTests.cs
// → 跑 InMemory fake，不需要 Docker
public sealed class InMemoryOrderRepositoryContractTests : OrderWriteRepositoryContract
{
    protected override Task<IOrderWriteRepository> CreateRepositoryAsync()
        => Task.FromResult<IOrderWriteRepository>(new InMemoryOrderRepository());
}

// tests/Product.Infrastructure.Tests/Contracts/EfOrderRepositoryContractTests.cs
// → 跑 EF Core + Testcontainers PostgreSQL，Docker-gated
public sealed class EfOrderRepositoryContractTests : OrderWriteRepositoryContract, IAsyncLifetime
{
    private PostgreSqlContainer? _pg;
    protected override bool RequiresDocker => true;

    public async ValueTask InitializeAsync() { _pg = new PostgreSqlBuilder().Build(); ... }

    protected override async Task<IOrderWriteRepository> CreateRepositoryAsync()
    {
        var db = new ProductDbContext(/* 指向 _pg 容器 */);
        await db.Database.EnsureCreatedAsync();
        return new EfOrderRepository(db);
    }
}
```

xUnit 自動把 base class 的 `[Fact]` 在每個 derived class 上各跑一輪：

| Adapter | 跑契約測試 | 何時跑 |
|---------|----------|-------|
| `InMemoryOrderRepository` | ✅ 6 facts | 每次 `dotnet test`（無 Docker 也跑） |
| `EfOrderRepository` | ✅ 同樣 6 facts | `DOCKER_INTEGRATION_TESTS=1` 時跑 |

**只要兩邊行為分裂，相同的 fact 在其中一邊會 fail**。例如：

- InMemory 把 `Money.Currency` 完整存進 Dictionary，EF 因為 mapping 漏設 `HasColumnName`
  把幣別欄位掛掉 → `Round_trip_preserves_..._Money_amounts` 在 EF 測試失敗
- InMemory 對未知 key 回 `null`，EF 因 query 寫錯丟例外 → `Get_for_unknown_id_returns_null`
  在 EF 測試失敗

**這就是 Contract Test 的價值**：強迫 fake 跟真實實作對齊，**測試替身不再是
self-fulfilling prophecy**。

本專案目前對兩個 Port 套用 Contract Test：

| Port | 契約位置 | 跑兩遍的測試數 |
|------|--------|--------------|
| `IOrderWriteRepository` | `tests/TestInfrastructure/Contracts/OrderWriteRepositoryContract.cs` | 6 |
| `ICachePort` | `tests/TestInfrastructure/Contracts/CachePortContract.cs` | 5 |

要新增更多 Port 的 contract，只要：
1. 寫一個繼承 `PortContractBase` 的 abstract class，定義 `[Fact]` 與抽象工廠方法
2. 在 `Product.Application.Tests/Contracts/` 加 InMemory 子類
3. 在 `Product.Infrastructure.Tests/Contracts/` 加 Real（Testcontainers）子類

---

## 環境準備與 5 分鐘上手

### 必裝

| 工具 | 版本 | 用途 |
|------|------|------|
| **.NET 10 RC SDK** | `10.0.100-rc.1` 或更新 | 編譯 + 跑測試 |
| **Git** | 任意 | 版本控制 |

### 選裝（跑 Testcontainers 測試才需要）

| 工具 | 用途 |
|------|------|
| **Docker / Podman / Colima** | 啟動真實 PostgreSQL / Redis 等容器 |

### 5 分鐘上手

```bash
# Clone
git clone git@github.com:ChunPingWang/monolithic-app-with-testcontainers-tutorial-for-dotnetcore.git
cd monolithic-app-with-testcontainers-tutorial-for-dotnetcore

# 編譯 + 跑全部測試（無 Docker 也能跑大部分）
dotnet build
dotnet test
# → 預期：89 passed, 23 skipped, 0 failed
# → Skipped 是 Testcontainers 測試（需 Docker）

# 啟動 WebApi
dotnet run --project src/WebApi/ECommerce.WebApi --urls "http://localhost:5099"

# 在另一個終端機探索
curl http://localhost:5099/health         # {"status":"ok"}
curl http://localhost:5099/               # 模組列表
curl http://localhost:5099/api/orders -X POST -H "Content-Type: application/json" -d '{...}'
# → 401 Unauthorized （fail-shut 設計）
```

### 啟用 Testcontainers 測試

```bash
DOCKER_INTEGRATION_TESTS=1 dotnet test tests/Product.Infrastructure.Tests/
```

---

## 專案目錄導覽

```
src/
├── SharedKernel/                    ← 三個 BC 共用的契約 + 基礎概念
│   ├── SharedKernel.Domain/         ← IAggregateRoot, Money, IOutbox（純 Domain 概念）
│   └── SharedKernel.Contracts/      ← Integration Events + MediatR Behaviors
│
├── Modules/
│   ├── Product/                     ← 商品 BC
│   │   ├── Product.Domain/          ← Order/Product 聚合根 + Domain Event
│   │   ├── Product.Application/     ← CQRS Handlers + 跨 BC 事件訂閱
│   │   ├── Product.Infrastructure/  ← EF Core / Redis / ES / MinIO Adapter
│   │   └── Product.Module/          ← 模組 DI 註冊入口
│   ├── Payment/                     ← 支付 BC（同樣 4 層）
│   └── Inventory/                   ← 庫存 BC（同樣 4 層）
│
├── Infrastructure/
│   └── Infrastructure.Web/          ← Keycloak JWT + FailShutHandler
│
└── WebApi/
    └── ECommerce.WebApi/            ← 唯一的 entry point

tests/
├── *.Domain.Tests/                  ← 純單元（Aggregate 行為驗證）
├── *.Application.Tests/             ← Handler + NSubstitute Mock Ports
├── *.Infrastructure.Tests/          ← Testcontainers 真實基礎設施驗證
├── EndToEnd.Tests/                  ← WebApplicationFactory 全鏈路（無 Docker）
├── Bdd.Tests/                       ← Reqnroll Gherkin 場景
├── Architecture.Tests/              ← NetArchTest 模組邊界守門員
└── TestInfrastructure/              ← Fakes + DockerProbe + DockerFactAttribute
```

### 為什麼每個 BC 都拆 4 層？

| 層 | 做什麼 | 不能依賴 |
|----|--------|---------|
| **.Domain** | 純業務概念，定義 Port | EF / MediatR / ASP.NET / **其他 BC** |
| **.Application** | 用例與事件處理 | EF / ASP.NET / **自己的 Infrastructure** |
| **.Infrastructure** | 外部資源實作 Adapter | 其他 BC 的 Infrastructure |
| **.Module** | DI 註冊入口 | — |

**規則由 NetArchTest 強制**（`tests/Architecture.Tests/`）。CI 跑這 26 條規則 →
任何違反立刻紅燈。**不靠團隊紀律，靠工具守衛**。

---

## DDD 戰術設計實作對照

| DDD 概念 | 在程式碼裡找 | 範例 |
|---------|------------|------|
| **Aggregate Root** | `IAggregateRoot` 實作 | `Order`, `Payment`, `Stock` |
| **Entity** | 有 ID 的可變物件 | `Product` |
| **Value Object** | `record` 或 `record struct` | `Money`, `Quantity`, `OrderId`, `IdempotencyKey` |
| **Domain Event** | `IDomainEvent` 實作 | `OrderEvent.OrderCreated`, `OrderEvent.OrderPaid` |
| **Integration Event** | `IntegrationEvent` 繼承 | `OrderCreatedEvent`, `PaymentCompletedEvent` |
| **Domain Service** | 純運算邏輯類別 | `PricingService`, `StockAllocationService` |
| **Repository (Port)** | Domain 層介面 | `IOrderWriteRepository`, `IPaymentWriteRepository` |
| **Repository (Adapter)** | Infrastructure 實作 | `EfOrderRepository`, `EfPaymentRepository` |
| **Bounded Context** | 一個 `Modules/Xxx/` 資料夾 | `Product`, `Payment`, `Inventory` |
| **Anti-Corruption Layer** | Mapper（domain → contract） | `OrderDomainEventMapper` |

---

## 測試金字塔

```
                  ╱╲
                 ╱  ╲           E2E + BDD (7)
                ╱ 少 ╲          全鏈路，無 Docker
               ╱──────╲
              ╱        ╲        Testcontainers Integration (23)
             ╱  中等    ╲       真實 PG / Redis（Docker-gated）
            ╱──────────╲
           ╱            ╲       Domain + Application (60)
          ╱    大量      ╲      + Architecture (26)
         ╱────────────────╲     純記憶體，毫秒級
```

| 測試專案 | 通過 | Skipped | 在驗證什麼 |
|---------|------|---------|-----------|
| `Architecture.Tests` | 26 | 0 | 模組邊界 / 層級依賴方向 / 命名規約 |
| `Product.Domain.Tests` | 14 | 0 | Order 狀態機、Money 計算 |
| `Product.Application.Tests` | 17 | 0 | PlaceOrderCommand + DomainEventCollector + **InMemory Contract Tests** |
| `Payment.Domain.Tests` | 7 | 0 | Payment 聚合根、冪等性規則 |
| `Payment.Application.Tests` | 5 | 0 | ProcessPayment Handler + Outbox 契約 |
| `Inventory.Domain.Tests` | 9 | 0 | Stock 聚合根、StockAllocationService |
| `Inventory.Application.Tests` | 4 | 0 | DeductInventory + 200 執行緒並發測試 |
| `Product.Infrastructure.Tests` | — | 17 | EF / Redis / SaveChangesInterceptor + **Real-adapter Contract Tests** |
| `Payment.Infrastructure.Tests` | — | 4 | EF Idempotency unique index、Outbox crash-recovery |
| `Inventory.Infrastructure.Tests` | — | 2 | Redis 分散式鎖（TTL、release token） |
| `EndToEnd.Tests` | 5 | 0 | HTTP → MediatR → 全 BC → Completed |
| `Bdd.Tests` | 2 | 0 | Reqnroll Gherkin 場景 |
| **總計** | **89** | **23** | |

---

## 常見初學者誤區

### ❌ 「Domain 直接用 EF Entity 就好」

```csharp
public class Order
{
    [Key] public Guid Id { get; set; }        // ← Domain 被 EF 污染
    [Required] public string Status { get; set; }
}
```

問題：Domain 認識 EF Core → Domain 就不能單獨測 → Domain 跟特定 ORM 綁死。
解法：Domain 是純 POCO，由 Infrastructure 的 `IEntityTypeConfiguration<>` 做對應。

### ❌ 「模組間共用一個 Order class 比較省事」

```csharp
// SharedKernel/Order.cs  ← ❌ 別這樣
public class Order { ... }
// 三個 BC 都引用同一個 Order
```

問題：所有 BC 對「Order 是什麼」必須達成共識 → 改一個欄位三個 BC 都受影響 →
回到了單體耦合的老路。
解法：每個 BC **定義自己的 Order 觀點**。Product 有完整 Order；Payment 只有
`OrderRef(Guid)`；Inventory 連 Order 都不認識。

### ❌ 「事件發出去就好，不用管收沒收到」

```csharp
await db.SaveChangesAsync();
await publisher.Publish(evt);  // ← 進程死了就丟了
```

解法：Outbox Pattern。事件先寫表（同交易），再非同步派送。背景 processor 是
安全網。

### ❌ 「測試裡 Mock DbContext 就好」

問題：Mock 出來的 DbContext 不會跑真實 SQL，EF mapping bug 在生產才爆炸。
解法：Domain / Application 層 Mock Port 沒問題；**Infrastructure 層測試
必須用 Testcontainers**。

### ❌ 「INotification handler 可以靠註冊順序控制」

問題：MediatR 不保證跨 assembly 的順序。今天能跑，明天加新 handler 就壞。
解法：把下游需要的資料放進事件 payload，不依賴順序。本專案 `PaymentCompletedEvent.Lines`
就是這個解法。

### ❌ 「Aggregate 直接 public set 就好」

```csharp
public class Order
{
    public OrderStatus Status { get; set; }  // ← 任何地方都可以亂改
}
```

問題：狀態不變量被破壞。任何人都能直接寫 `order.Status = Completed`，跳過所有
業務檢查。
解法：private set + 行為方法（`MarkPaid` / `Complete` / `Cancel`）。

### ❌ 「分散式鎖直接 `lock(this)` 就好」

問題：`lock` 只在單一 .NET 進程內有效。多副本部署照樣超賣。
解法：Redis / etcd / ZooKeeper 等分散式鎖。**釋放時要比對 token 防誤刪**。

---

## 專有名詞表

| 詞 | 中文 | 解釋 |
|----|------|------|
| **Aggregate** | 聚合 | 一群有共同生命週期的物件 |
| **Aggregate Root** | 聚合根 | 聚合的對外唯一入口，保護一致性 |
| **Anti-Corruption Layer** | 防腐層 | BC 邊界上的轉譯層，避免外部模型污染 |
| **Bounded Context** | 限界上下文 | 領域語言一致的範圍 |
| **CQRS** | 命令查詢分離 | 讀寫分兩條路徑 |
| **DDD** | 領域驅動設計 | 用業務語言設計軟體 |
| **Domain Event** | 領域事件 | BC 內部發生的事 |
| **Entity** | 實體 | 有唯一身份、可變的物件 |
| **Event Bus** | 事件匯流排 | 進程內或跨進程的事件派送機制 |
| **Hexagonal Architecture** | 六角形架構 | Domain 在中心，Adapter 在外圍 |
| **Idempotency** | 冪等 | 同一操作做 1 次跟 N 次結果相同 |
| **Integration Event** | 整合事件 | BC 之間對外發送的事 |
| **Modular Monolith** | 模組化單體 | 一個部署單元但內部模組化 |
| **Outbox Pattern** | 收件匣模式 | 事件先寫表再非同步派送，保 at-least-once |
| **Port / Adapter** | 埠 / 適配器 | Domain 定義介面，Infrastructure 提供實作 |
| **Saga** | — | 跨服務長交易補償 |
| **Schema Isolation** | Schema 隔離 | 同一 DB 不同 schema 給不同模組 |
| **Testcontainers** | — | 測試啟動真實 Docker 容器 |
| **Ubiquitous Language** | 統一語言 | BC 內部使用的領域語言 |
| **Value Object** | 值物件 | 用值比較相等性的不可變物件 |

---

## 學習建議

1. **先讀 `testcontainers-monolith-dotnet.md`** — 完整教程文件（中文，14 章）
2. **跑 `dotnet test`** — 確認 89 個測試都過
3. **打開 `src/Modules/Product/Product.Domain/Model/Order.cs`** — 看一個完整的 Aggregate Root
4. **打開 `tests/Product.Domain.Tests/OrderAggregateTests.cs`** — 看怎麼測 Domain
5. **打開 `tests/EndToEnd.Tests/HappyPathTests.cs`** — 看怎麼用 WebApplicationFactory 測全鏈路
6. **打開 `tests/Architecture.Tests/ModuleBoundaryTests.cs`** — 看 BC 邊界怎麼用程式碼守衛
7. **打開 `tests/Payment.Infrastructure.Tests/Persistence/OutboxCrashRecoveryTests.cs`** — 看 Testcontainers 怎麼驗證崩潰恢復
8. **試著違反一條 Architecture 規則** — 比方說在 `Product.Domain` 加 `using Microsoft.EntityFrameworkCore;`，跑 `dotnet test tests/Architecture.Tests/` → 看 CI 怎麼罵你

> **這份程式碼是教學工程，不是 toy example**。每個檔案、每個測試、每條規則
> 都有它的理由。慢慢看，邊看邊改，邊改邊跑測試 — 那是最快的學習方法。

---

## 延伸閱讀

- **DDD 原典**：Eric Evans《Domain-Driven Design》、Vaughn Vernon《Implementing DDD》
- **Modular Monolith**：Kamil Grzybek's blog — https://www.kamilgrzybek.com/blog/
- **Outbox Pattern**：https://microservices.io/patterns/data/transactional-outbox.html
- **MediatR**：https://github.com/jbogard/MediatR
- **Testcontainers for .NET**：https://dotnet.testcontainers.org
- **NetArchTest**：https://github.com/BenMorris/NetArchTest

---

授權：教學用途，自由 fork / clone / 改寫。
