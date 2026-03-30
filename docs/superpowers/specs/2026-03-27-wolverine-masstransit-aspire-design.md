# Design: Wolverine + MassTransit Aspire PoC

**Date:** 2026-03-27
**Status:** Approved

---

## Overview

A .NET 10 Aspire solution demonstrating interoperability between two messaging frameworks:

- **WolverineHost** — Minimal API using `Wolverine.Http` with transactional inbox/outbox backed by PostgreSQL
- **MassTransitHost** — ASP.NET Core MVC with MediatR and MassTransit v8

Both services share Azure Service Bus (emulator) as the transport and reference a common `PocWolverine.Contracts` project for message contracts.

---

## Solution Structure

```
PocWolverine.sln
├── PocWolverine.AppHost/          ← .NET Aspire orchestration host
├── PocWolverine.ServiceDefaults/  ← Shared Aspire telemetry/health defaults
├── PocWolverine.Contracts/        ← Shared message contracts (events + commands)
├── PocWolverine.WolverineHost/    ← Wolverine.Http + Wolverine.AzureServiceBus + Wolverine.Postgresql
└── PocWolverine.MassTransitHost/  ← ASP.NET MVC + MediatR + MassTransit v8
```

---

## Message Contracts (`PocWolverine.Contracts`)

Uses `[EntityName]` from `MassTransit.Abstractions` to pin ASB entity names. Both Wolverine (via interop) and MassTransit read these names.

```csharp
// Events — published to topics
[EntityName("order-placed")]
public record OrderPlaced(Guid OrderId, string ProductCode, int Quantity);

[EntityName("order-shipped")]
public record OrderShipped(Guid OrderId, string TrackingNumber);

// Commands — sent to queues
[EntityName("process-order")]
public record ProcessOrder(Guid OrderId, string Instructions);

[EntityName("cancel-order")]
public record CancelOrder(Guid OrderId, string Reason);
```

### ASB Topology

| Entity         | Type  | Producer         | Consumer         |
|----------------|-------|------------------|------------------|
| `order-placed` | Topic | WolverineHost    | MassTransitHost  |
| `process-order`| Queue | WolverineHost    | MassTransitHost  |
| `order-shipped`| Topic | MassTransitHost  | WolverineHost    |
| `cancel-order` | Queue | MassTransitHost  | WolverineHost    |

---

## Use Cases

### UC1 — Wolverine publishes event → MassTransit consumes
- **Trigger:** `POST /orders` on WolverineHost
- **Flow:** `OrderEndpoints.Post()` returns `OrderPlaced` in tuple → Wolverine outbox → ASB topic `order-placed` → `OrderPlacedConsumer` in MassTransitHost

### UC2 — Wolverine sends command → MassTransit consumes
- **Trigger:** `POST /orders/{id}/process` on WolverineHost
- **Flow:** `OrderEndpoints.Process()` returns `ProcessOrder` in tuple → Wolverine outbox → ASB queue `process-order` → `ProcessOrderConsumer` in MassTransitHost

### UC3 — MassTransit publishes event → Wolverine consumes
- **Trigger:** `POST /shipments/{id}/ship` on MassTransitHost
- **Flow:** `ShipmentsController` → MediatR `ShipOrderCommand` → `ShipOrderCommandHandler` → `IPublishEndpoint.Publish(OrderShipped)` → ASB topic `order-shipped` → `OrderShippedHandler` in WolverineHost

### UC4 — MassTransit sends command → Wolverine consumes
- **Trigger:** `POST /orders/{id}/cancel` on MassTransitHost
- **Flow:** `OrdersController` → MediatR `CancelOrderCommand` → `CancelOrderCommandHandler` → `ISendEndpointProvider.Send(CancelOrder)` → ASB queue `cancel-order` → `CancelOrderHandler` in WolverineHost

---

## Aspire AppHost

```csharp
var messaging = builder.AddAzureServiceBus("messaging").RunAsEmulator();
var postgres   = builder.AddPostgres("postgres").AddDatabase("wolverine-outbox");

builder.AddProject<Projects.PocWolverine_WolverineHost>("wolverine-host")
    .WithReference(messaging).WithReference(postgres)
    .WaitFor(messaging).WaitFor(postgres);

builder.AddProject<Projects.PocWolverine_MassTransitHost>("masstransit-host")
    .WithReference(messaging)
    .WaitFor(messaging);
```

Connection strings injected as `ConnectionStrings__messaging` and `ConnectionStrings__wolverine-outbox`.

---

## WolverineHost Design

### Key Packages
- `Wolverine`
- `Wolverine.Http`
- `Wolverine.AzureServiceBus`
- `Wolverine.Postgresql`
- `Aspire.Azure.Messaging.ServiceBus`
- `PocWolverine.Contracts` (project ref)

### Transport Configuration
```csharp
opts.UseAzureServiceBus(connectionString)
    .EnableInteropWithMassTransit()
    .AutoProvision()
    .ToTopic("order-placed")                         // UC1 outbound
    .ToQueue("process-order")                        // UC2 outbound
    .SubscribeToTopic("order-shipped",               // UC3 inbound
        s => s.SubscriptionName = "wolverine-host")
    .ListenToQueue("cancel-order");                  // UC4 inbound
```

### Transactional Outbox
```csharp
opts.PersistMessagesWithPostgresql(postgresConnectionString);
```
Messages returned from HTTP endpoints are written to the Postgres outbox atomically and relayed to ASB by a background process.

### HTTP Endpoints (`Wolverine.Http`)
```csharp
public static class OrderEndpoints
{
    [WolverinePost("/orders")]
    public static (CreationResponse, OrderPlaced) Post(CreateOrderRequest req)
        => (new CreationResponse($"/orders/{req.OrderId}"),
            new OrderPlaced(req.OrderId, req.ProductCode, req.Quantity));

    [WolverinePost("/orders/{id}/process")]
    public static (AcceptResponse, ProcessOrder) Process(Guid id, ProcessOrderRequest req)
        => (new AcceptResponse(), new ProcessOrder(id, req.Instructions));
}
```

### Inbound Handlers
```csharp
public static class OrderShippedHandler   // UC3
{
    public static void Handle(OrderShipped msg) { /* log / process */ }
}

public static class CancelOrderHandler    // UC4
{
    public static void Handle(CancelOrder msg) { /* log / process */ }
}
```

---

## MassTransitHost Design

### Key Packages
- `MassTransit` v8
- `MassTransit.Azure.ServiceBus.Core` v8
- `MediatR`
- `Microsoft.Extensions.DependencyInjection` (MediatR registration)
- `Aspire.Azure.Messaging.ServiceBus`
- `PocWolverine.Contracts` (project ref)

### Transport Configuration
```csharp
services.AddMassTransit(x =>
{
    x.SetKebabCaseEndpointNameFormatter();   // must be called explicitly here
    x.AddConsumer<OrderPlacedConsumer>();
    x.AddConsumer<ProcessOrderConsumer>();

    x.UsingSmarterAzureServiceBus(
        connectionString,
        transportType: "",          // empty = default AMQP; "AmqpWebSockets" for emulator if needed
        useDefaultFilters: true);
});
```
Actual signature: `UsingSmarterAzureServiceBus(connectionString, transportType, useDefaultFilters, customConfig)`.
The method internally calls `configurator.Host(connectionString)`, attaches `DeadLetterConfigurationObserver`, and calls `configurator.ConfigureEndpoints(context)` — no need to call those manually.
`SetKebabCaseEndpointNameFormatter()` must be called explicitly in `AddMassTransit` since `UsingSmarterAzureServiceBus` does not call it (only `UsingSmarterMessageBroker` does).

### MVC Controllers
- `OrdersController`: `POST /orders/{id}/cancel` → dispatches `CancelOrderCommand` via MediatR
- `ShipmentsController`: `POST /shipments/{id}/ship` → dispatches `ShipOrderCommand` via MediatR

### MediatR Handlers (Outbound)
```csharp
// UC3
public class ShipOrderCommandHandler(IPublishEndpoint publish) : IRequestHandler<ShipOrderCommand>
{
    public Task Handle(ShipOrderCommand req, CancellationToken ct)
        => publish.Publish(new OrderShipped(req.OrderId, req.TrackingNumber), ct);
}

// UC4
public class CancelOrderCommandHandler(ISendEndpointProvider sender) : IRequestHandler<CancelOrderCommand>
{
    public async Task Handle(CancelOrderCommand req, CancellationToken ct)
    {
        var ep = await sender.GetSendEndpoint(new Uri("queue:cancel-order"));
        await ep.Send(new CancelOrder(req.OrderId, req.Reason), ct);
    }
}
```

### MassTransit Consumers (Inbound)
```csharp
public class OrderPlacedConsumer : IConsumer<OrderPlaced>    // UC1
{
    public Task Consume(ConsumeContext<OrderPlaced> ctx) { /* log / process */ return Task.CompletedTask; }
}

public class ProcessOrderConsumer : IConsumer<ProcessOrder>  // UC2
{
    public Task Consume(ConsumeContext<ProcessOrder> ctx) { /* log / process */ return Task.CompletedTask; }
}
```

---

## Error Handling

| Layer | Mechanism |
|-------|-----------|
| Wolverine outbound | Transactional outbox — retries relay until ASB accepts |
| Wolverine inbound  | Default retry policy; configurable via `opts.Policies` |
| MassTransit inbound | `DeadLetterConfigurationObserver` auto-configures `_error` + `_skipped` queues; default retry policy |
| MassTransit outbound | Standard MassTransit producer exception propagation to MediatR handler |

---

## Interop Wire Format

`EnableInteropWithMassTransit()` makes Wolverine use MassTransit's envelope format:

```json
{
  "messageId": "...",
  "messageType": ["urn:message:PocWolverine.Contracts:OrderPlaced"],
  "message": { "orderId": "...", "productCode": "...", "quantity": 1 },
  "headers": {}
}
```

Both sides speak the same wire format with no custom serialization needed.

---

## Topic Subscriptions

| Topic | Subscription Name | Created By |
|-------|------------------|------------|
| `order-placed` | `order-placed-consumer` (auto, from consumer name) | MassTransit `AutoProvision` |
| `order-shipped` | `wolverine-host` (explicit config) | Wolverine `AutoProvision` |
