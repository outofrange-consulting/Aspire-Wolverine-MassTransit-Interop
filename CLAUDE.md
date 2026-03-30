# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## What This Is

A .NET 10 Aspire PoC demonstrating **Wolverine ↔ MassTransit interoperability** over Azure Service Bus. Two services exchange messages (events via topics, commands via queues) using different messaging frameworks but a shared wire format.

## Build & Run

```bash
# Build the entire solution
rtk dotnet build PocWolverine.slnx

# Run the full distributed app (ASB emulator + Postgres + both hosts + dashboard)
aspire start

# Restart after changes (auto-stops previous instance)
aspire start

# Check resource status
aspire describe

# View logs for a specific service
aspire otel logs wolverine-host
aspire otel logs masstransit-host

# Stop everything
aspire stop
```

There are no tests in this PoC. Verification is done via `curl` to service endpoints and `aspire otel traces`/`aspire otel logs` commands — **always self-verify changes rather than asking the user to test**.

## Solution Structure

```
PocWolverine.slnx
├── PocWolverine.AppHost/          ← Aspire orchestration (ASB emulator, Postgres, service wiring)
├── PocWolverine.ServiceDefaults/  ← Shared OpenTelemetry/health/service-discovery config
├── PocWolverine.Contracts/        ← Shared message contracts (events + commands + entity names)
├── PocWolverine.WolverineHost/    ← Wolverine.Http + ASB transport + PostgreSQL outbox
├── PocWolverine.MassTransitHost/  ← ASP.NET MVC + MediatR + MassTransit v8
└── PocWolverine.Dashboard/        ← Blazor Server UI to trigger and observe all use cases
```

## Architecture — Four Use Cases

| UC | Flow | Transport | Type |
|----|------|-----------|------|
| 1 | WolverineHost → MassTransitHost | Topic `order-placed` | Event |
| 2 | WolverineHost → MassTransitHost | Queue `process-order` | Command |
| 3 | MassTransitHost → WolverineHost | Topic `order-shipped` | Event |
| 4 | MassTransitHost → WolverineHost | Queue `cancel-order` | Command |

**WolverineHost** uses tuple returns from HTTP endpoints to publish/send messages through a PostgreSQL transactional outbox. **MassTransitHost** uses MediatR handlers to dispatch MassTransit publish/send operations from MVC controllers.

Interop works because Wolverine's `.UseMassTransitInterop()` makes it speak MassTransit's envelope wire format (`messageType` URNs, nested `message` body).

## Key Conventions

- **Message entity names** are centralized in `PocWolverine.Contracts/Messages.cs` using `[EntityName]` attributes and static name classes (`TopicNames`, `QueueNames`, `SubscriptionNames`).
- **ASB emulator** runs with persistent container lifetime on fixed ports (AMQP 5672, HTTP management 5300). A separate management connection string is needed for auto-provisioning.
- Target framework is **.NET 10** (`Directory.Build.props`).
