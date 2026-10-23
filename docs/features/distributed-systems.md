# Distributed Systems Infrastructure

> Event-driven architecture, guaranteed delivery, distributed locking, sagas, and resilience — all config-driven.

---

## Overview

The distributed systems layer provides 5 foundational components that allow SCRIPE to scale from monolith to microservices with **zero code changes** — only configuration toggles in `appsettings.json`.

| Component | Monolith (Default) | Distributed |
|---|---|---|
| Event Bus | AstraFlow in-process | RabbitMQ via MassTransit |
| Outbox Pattern | EF Core interceptor + Hangfire | Same |
| Distributed Locking | SemaphoreSlim | Redis LockTake/Release |
| Saga Orchestrator | In-process sequential | Same |
| Resilience | Polly retry/circuit breaker | Same |

---

## Architecture

```mermaid
graph TB
    subgraph "Domain Layer"
        AE[AggregateRoot<br/>AddDomainEvent]
    end

    subgraph "Outbox Pattern"
        OI[OutboxInterceptor<br/>EF SaveChanges]
        OT[(OutboxMessages<br/>Table)]
        OP[OutboxProcessor<br/>Hangfire Job]
    end

    subgraph "Event Bus"
        EB{IEventBus}
        IP[InProcessEventBus<br/>AstraFlow]
        RQ[RabbitMqEventBus<br/>MassTransit]
    end

    subgraph "Consumers"
        H1[Handler A]
        H2[Handler B]
        IN[(InboxMessages<br/>Dedup)]
    end

    subgraph "Supporting"
        DL{IDistributedLock}
        SA[SagaOrchestrator]
        RE[Resilience Pipeline]
    end

    AE -->|saves entity| OI
    OI -->|same transaction| OT
    OP -->|polls unprocessed| OT
    OP -->|publishes| EB
    EB --> IP
    EB --> RQ
    IP --> H1
    IP --> H2
    H1 -.->|checks dedup| IN
```

---

## 1. Integration Events & Event Bus

### Domain Events vs Integration Events

| | Domain Events | Integration Events |
|---|---|---|
| **Scope** | Within a bounded context | Across module boundaries |
| **Transport** | Always in-process (AstraFlow) | Configurable (AstraFlow or RabbitMQ) |
| **Interface** | `IDomainEvent` | `IIntegrationEvent` |
| **Publisher** | `IDomainEventPublisher` | `IEventBus` |
| **Guaranteed?** | No (in-memory) | Yes (via outbox) |

### Defining an Integration Event

```csharp
// In your module's domain/events folder
public record OrderCreatedEvent(
    Guid OrderId,
    string CustomerName,
    decimal Total
) : IntegrationEvent;   // Inherits EventId, OccurredOn, EventType
```

### Publishing via Event Bus

```csharp
public class CreateOrderCommandHandler : ICommandHandler<CreateOrderCommand, Guid>
{
    private readonly IEventBus _eventBus;

    public async Task<Result<Guid>> Handle(CreateOrderCommand cmd, CancellationToken ct)
    {
        // ... create order ...

        await _eventBus.PublishAsync(new OrderCreatedEvent(
            order.Id,
            order.CustomerName,
            order.Total
        ), ct);

        return Result.Success(order.Id);
    }
}
```

### Handling Integration Events

```csharp
// In ANY module (cross-module communication)
public class OrderCreatedHandler
    : INotificationHandler<IntegrationEventNotification<OrderCreatedEvent>>
{
    public async Task Handle(
        IntegrationEventNotification<OrderCreatedEvent> notification,
        CancellationToken ct)
    {
        var evt = notification.Event;
        // React: update inventory, send email, update analytics, etc.
    }
}
```

### Configuration

```json
{
  "EventBus": {
    "Provider": "InProcess",          // "InProcess" or "RabbitMQ"
    "UseOutbox": true,                // Guaranteed delivery via outbox
    "MaxRetryAttempts": 5,
    "RabbitMqHost": "localhost",      // Only when Provider = "RabbitMQ"
    "RabbitMqUsername": "guest",
    "RabbitMqPassword": "guest"
  }
}
```

### Key Files

| File | Layer | Purpose |
|---|---|---|
| `Core.Application/Events/IIntegrationEvent.cs` | Application | Interface + base record |
| `Core.Application/Events/IEventBus.cs` | Application | Bus abstraction |
| `Core.Application/Events/IntegrationEventNotification.cs` | Application | AstraFlow wrapper |
| `Core.Infrastructure/Events/EventBusOptions.cs` | Infrastructure | Configuration |
| `Core.Infrastructure/Events/InProcessEventBus.cs` | Infrastructure | AstraFlow implementation |
| `Core.Infrastructure/Events/RabbitMqEventBus.cs` | Infrastructure | MassTransit placeholder |

---

## 2. Outbox Pattern

### Why Outbox?

Without outbox, this can happen:

```
1. Save Order to DB        ✅ Committed
2. Publish OrderCreated    ❌ App crashes here
3. Event is LOST forever   💀
```

With outbox:

```
1. Save Order to DB        ┐
2. Save OutboxMessage      ┘ Same DB transaction — atomic
3. App crashes             ✅ OutboxMessage is still in DB
4. OutboxProcessor picks   ✅ Publishes on retry
```

### How It Works

```mermaid
sequenceDiagram
    participant App as Application
    participant OI as OutboxInterceptor
    participant DB as Database
    participant OP as OutboxProcessor
    participant EB as EventBus

    App->>DB: SaveChangesAsync()
    OI->>OI: Scan aggregates for DomainEvents
    OI->>DB: INSERT OutboxMessages (same transaction)
    OI->>OI: Clear DomainEvents from aggregates
    DB-->>App: Transaction committed

    Note over OP: Every 15 seconds (Hangfire)
    OP->>DB: SELECT WHERE ProcessedOn IS NULL
    OP->>EB: PublishAsync(event)
    OP->>DB: SET ProcessedOn = NOW
```

### OutboxMessage Schema

| Column | Type | Description |
|---|---|---|
| `Id` | `Guid` | Unique message ID (= EventId) |
| `Type` | `string(500)` | CLR type for deserialization |
| `Content` | `nvarchar(max)` | JSON payload |
| `OccurredOn` | `DateTime` | When the event occurred |
| `ProcessedOn` | `DateTime?` | When published (null = pending) |
| `RetryCount` | `int` | Number of publish attempts |
| `Error` | `string?` | Last error message |

### Retry & Dead-Letter Logic

- **Max retries**: 5 attempts
- **On failure**: Increment `RetryCount`, save error message
- **After 5 retries**: Message is dead-lettered (logged at CRITICAL level)
- **Cleanup**: Processed messages deleted after 7 days

### InboxMessage (Idempotent Consumer)

Prevents double-processing when the same event is delivered twice:

```csharp
// In your handler
public async Task Handle(OrderCreatedEvent evt, CancellationToken ct)
{
    var inbox = await _db.InboxMessages
        .FindAsync(evt.EventId, nameof(MyHandler));

    if (inbox is not null)
        return; // Already processed

    // Process event...

    _db.InboxMessages.Add(new InboxMessage
    {
        EventId = evt.EventId,
        HandlerName = nameof(MyHandler),
        ProcessedOn = DateTime.UtcNow
    });

    await _db.SaveChangesAsync(ct);
}
```

### PostgreSQL Identity Schema Upgrade

Identity's PostgreSQL outbox and inbox are owned by the `identity` schema. The schema-partitioning migration moves the historical `public` tables into that schema so pending outbox events and inbox deduplication keys remain visible after the upgrade. If an earlier startup has already created destination tables, the migration merges source rows; conflicting outbox rows with the same ID and different contents fail the migration for operator reconciliation. The migration does not silently discard conflicting history.

### Key Files

| File | Purpose |
|---|---|
| `Core.Infrastructure/Outbox/OutboxMessage.cs` | Entity + EF config + filtered index |
| `Core.Infrastructure/Outbox/InboxMessage.cs` | Idempotent consumer dedup |
| `Core.Infrastructure/Outbox/OutboxInterceptor.cs` | EF SaveChanges interceptor |
| `Core.Infrastructure/Outbox/OutboxProcessor.cs` | Hangfire polling job |
| `Core.Infrastructure/Outbox/OutboxCleanupJob.cs` | 7-day retention purge |
| `Core.Infrastructure/Outbox/OutboxDbContext.cs` | Dedicated DbContext |

---

## 3. Distributed Locking

### When to Use

- Preventing duplicate processing of the same resource
- Ensuring only one instance processes a scheduled job
- Protecting critical sections in multi-instance deployments

### Usage

```csharp
public class ProcessPaymentHandler
{
    private readonly IDistributedLock _lock;

    public async Task<Result> Handle(ProcessPaymentCommand cmd, CancellationToken ct)
    {
        // Try to acquire lock (non-blocking)
        await using var lockHandle = await _lock.TryAcquireAsync(
            resource: $"payment:{cmd.OrderId}",
            expiry: TimeSpan.FromMinutes(2),
            ct: ct
        );

        if (lockHandle is null)
            return Result.Failure("Payment is already being processed");

        // Critical section — guaranteed single execution
        await ChargeCard(cmd.OrderId);
        return Result.Success();
        // Lock auto-released on dispose
    }
}
```

```csharp
// Blocking variant — waits up to 10s
await using var lockHandle = await _lock.AcquireAsync(
    resource: $"payment:{cmd.OrderId}",
    expiry: TimeSpan.FromMinutes(2),
    waitTimeout: TimeSpan.FromSeconds(10),
    ct: ct
);
// Lock acquired or TimeoutException thrown
```

### Implementations

| Provider | Use Case | Safety |
|---|---|---|
| `InMemoryDistributedLock` | Single instance / monolith | `SemaphoreSlim` + auto-expiry timer |
| `RedisDistributedLock` | Multi-instance / distributed | Redis `LockTake`/`LockRelease` + exponential backoff |

### Configuration

```json
{
  "DistributedLock": {
    "Provider": "InMemory"   // "InMemory" or "Redis"
  }
}
```

> Redis locking reuses the existing `IConnectionMultiplexer` registered for caching — no additional Redis connection needed.

### Key Files

| File | Purpose |
|---|---|
| `Core.Application/Abstractions/IDistributedLock.cs` | Interface with `IAsyncDisposable` handles |
| `Core.Infrastructure/Locking/InMemoryDistributedLock.cs` | SemaphoreSlim per resource |
| `Core.Infrastructure/Locking/RedisDistributedLock.cs` | Redis + DistributedLockOptions |

---

## 4. Saga Orchestrator

### When to Use

- Multi-step workflows that must all succeed or all roll back
- Distributed transactions across multiple services/repositories
- Long-running business processes (order → payment → shipping)

### Defining a Saga

```csharp
public class PlaceOrderState
{
    public Guid OrderId { get; set; }
    public Guid PaymentId { get; set; }
    public bool InventoryReserved { get; set; }
}

public class PlaceOrderSaga : SagaBase<PlaceOrderState>
{
    public override string Name => "PlaceOrder";

    public PlaceOrderSaga(PlaceOrderState state) : base(state)
    {
        AddStep(
            name: "Reserve Inventory",
            execute: async (s, ct) =>
            {
                await _inventoryService.Reserve(s.OrderId, ct);
                s.InventoryReserved = true;
            },
            compensate: async (s, ct) =>
            {
                await _inventoryService.Release(s.OrderId, ct);
            }
        );

        AddStep(
            name: "Charge Payment",
            execute: async (s, ct) =>
            {
                s.PaymentId = await _paymentService.Charge(s.OrderId, ct);
            },
            compensate: async (s, ct) =>
            {
                await _paymentService.Refund(s.PaymentId, ct);
            }
        );

        AddStep(
            name: "Send Confirmation",
            execute: async (s, ct) =>
            {
                await _emailService.SendOrderConfirmation(s.OrderId, ct);
            }
            // No compensate — email can't be unsent
        );
    }
}
```

### Executing a Saga

```csharp
public class PlaceOrderHandler
{
    private readonly SagaOrchestrator _orchestrator;

    public async Task<Result<Guid>> Handle(PlaceOrderCommand cmd, CancellationToken ct)
    {
        var saga = new PlaceOrderSaga(new PlaceOrderState { OrderId = cmd.OrderId });
        var result = await _orchestrator.ExecuteAsync(saga, ct);

        if (result.IsSuccess)
            return Result.Success(result.State.OrderId);

        // All completed steps have been compensated
        return Result.Failure(
            $"Order placement failed at '{result.FailedStepName}': {result.Error?.Message}. " +
            $"Compensated: [{string.Join(", ", result.CompensatedSteps)}]"
        );
    }
}
```

### Execution Flow

```mermaid
flowchart LR
    S1[Reserve Inventory] -->|✅| S2[Charge Payment]
    S2 -->|✅| S3[Send Email]
    S3 -->|✅| Done[✅ Success]
    S2 -->|❌ Fails| C1[↩ Compensate S1]
    C1 --> Fail[❌ Failure + Trace]
```

### Key Files

| File | Purpose |
|---|---|
| `Core.Application/Sagas/ISaga.cs` | ISaga, SagaStep, SagaResult, SagaBase |
| `Core.Infrastructure/Sagas/SagaOrchestrator.cs` | Sequential execution + reverse compensation |

---

## 5. Resilience (Circuit Breaker + Retry)

### When to Use

- HTTP calls to external services (payment gateways, 3rd-party APIs)
- Cross-service communication in microservice deployments
- Any unreliable external dependency

### Usage

```csharp
// In DI setup
services.AddResilientHttpClient("PaymentGateway", configuration, client =>
{
    client.BaseAddress = new Uri("https://api.payment.com");
});

// In your service
public class PaymentService
{
    private readonly HttpClient _client;

    public PaymentService(IHttpClientFactory factory)
    {
        _client = factory.CreateClient("PaymentGateway");
        // Polly policies (retry, circuit breaker, timeout) are pre-configured
    }

    public async Task<PaymentResult> ChargeAsync(decimal amount)
    {
        var response = await _client.PostAsJsonAsync("/charge", new { amount });
        // Retries automatically on transient failures
        // Circuit opens after 5 consecutive failures
        // Times out after 30 seconds
        return await response.Content.ReadFromJsonAsync<PaymentResult>();
    }
}
```

### Configuration

```json
{
  "Resilience": {
    "Retry": {
      "MaxRetries": 3,
      "BackoffType": "Exponential",
      "BaseDelayMs": 500,
      "MaxDelayMs": 30000,
      "UseJitter": true
    },
    "CircuitBreaker": {
      "FailureThreshold": 5,
      "BreakDurationSec": 30,
      "SamplingDurationSec": 60,
      "MinimumThroughput": 10
    },
    "Timeout": {
      "TimeoutSec": 30
    }
  }
}
```

### Policy Behavior

```mermaid
stateDiagram-v2
    [*] --> Closed: Normal operation
    Closed --> Open: Failure threshold exceeded
    Open --> HalfOpen: Break duration elapsed
    HalfOpen --> Closed: Test request succeeds
    HalfOpen --> Open: Test request fails
```

### Key Files

| File | Purpose |
|---|---|
| `Core.Infrastructure/Resilience/ResilienceConfiguration.cs` | Options + DI extension |

---

## DI Registration

All components are registered in `Core.Infrastructure/DependencyInjection.cs`:

```csharp
// Event Bus (InProcess or RabbitMQ)
services.AddSingleton<IEventBus, InProcessEventBus>();

// Outbox
services.AddScoped<OutboxInterceptor>();
services.AddSingleton<OutboxProcessor>();
services.AddSingleton<OutboxCleanupJob>();
services.AddDbContext<OutboxDbContext>(...);

// Locking (InMemory or Redis)
services.AddSingleton<IDistributedLock, InMemoryDistributedLock>();

// Saga
services.AddScoped<SagaOrchestrator>();
```

---

## Full Configuration Reference

```json
{
  "EventBus": {
    "Provider": "InProcess",
    "UseOutbox": true,
    "MaxRetryAttempts": 5,
    "RabbitMqHost": "localhost",
    "RabbitMqUsername": "guest",
    "RabbitMqPassword": "guest"
  },
  "DistributedLock": {
    "Provider": "InMemory"
  },
  "Resilience": {
    "Retry": { "MaxRetries": 3, "BackoffType": "Exponential", "BaseDelayMs": 500 },
    "CircuitBreaker": { "FailureThreshold": 5, "BreakDurationSec": 30 },
    "Timeout": { "TimeoutSec": 30 }
  }
}
```

---

## Related Features

- [Architecture Overview](../architecture.md) — SCRIPE, DDD, layers
- [Technical Reference](../TECHNICAL_REFERENCE.md) — Pipeline, tenancy, security
- [Audit Logging](audit-logging.md) — Events integrated with audit pipeline
