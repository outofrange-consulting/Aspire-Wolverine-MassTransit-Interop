# PR: Add MassTransit interop for Azure Service Bus topics and subscriptions

## Problem

`UseMassTransitInterop()` is only available on ASB queue endpoints. Topics/subscriptions have `InteropWith(IAzureServiceBusEnvelopeMapper)` for custom mappers but no built-in MassTransit support.

The blocker: `EnvelopeMapper.InteropWithMassTransit()` requires `IMassTransitInteropEndpoint`, which includes `MassTransitReplyUri()` and `TranslateMassTransitToWolverineUri()` — queue-centric request/response concepts that don't apply to pub/sub.

## Design

Split `IMassTransitInteropEndpoint` into two levels:

```
IMassTransitInteropEndpoint (base)
  └── MassTransitUri()                          // destination address

IMassTransitInteropWithResponseEndpoint : IMassTransitInteropEndpoint (derived)
  ├── MassTransitReplyUri()                     // reply address (queues only)
  └── TranslateMassTransitToWolverineUri(Uri)   // URI translation (queues only)
```

- Topics/subscriptions implement the **base** interface
- Queues/RabbitMQ implement the **derived** interface
- `MassTransitJsonSerializer` accepts the base interface, conditionally handles response URIs
- `EnvelopeMapper.InteropWithMassTransit()` only writes response headers for derived endpoints

## Files to Change (9 files, 0 new)

| File | Change |
|------|--------|
| `src/Wolverine/Runtime/Interop/MassTransit/IMassTransitInteropEndpoint.cs` | Split into base + derived interface |
| `src/Wolverine/Runtime/Interop/MassTransit/MassTransitJsonSerializer.cs` | Accept base interface, conditional response URI mapping |
| `src/Wolverine/Transports/EnvelopeMapper.cs` | Conditional response header writing |
| `src/Transports/Azure/Wolverine.AzureServiceBus/Internal/AzureServiceBusQueue.cs` | Implement `IMassTransitInteropWithResponseEndpoint` |
| `src/Transports/Azure/Wolverine.AzureServiceBus/Internal/AzureServiceBusTopic.cs` | Implement `IMassTransitInteropEndpoint`, add `UseMassTransitInterop()` |
| `src/Transports/Azure/Wolverine.AzureServiceBus/Internal/AzureServiceBusSubscription.cs` | Implement `IMassTransitInteropEndpoint`, add `UseMassTransitInterop()` |
| `src/Transports/Azure/Wolverine.AzureServiceBus/AzureServiceBusTopicSubscriberConfiguration.cs` | Add `UseMassTransitInterop()` |
| `src/Transports/Azure/Wolverine.AzureServiceBus/AzureServiceBusSubscriptionListenerConfiguration.cs` | Add `UseMassTransitInterop()` |
| `src/Transports/RabbitMQ/Wolverine.RabbitMQ/Internal/RabbitMqEndpoint.MassTransit.cs` | Change to `IMassTransitInteropWithResponseEndpoint` |

## Key Changes

### IMassTransitInteropEndpoint.cs — Split interfaces

```csharp
// Base: just destination URI (topics, subscriptions, queues)
public interface IMassTransitInteropEndpoint
{
    Uri? MassTransitUri();
}

// Derived: adds reply/translate for request/response (queues only)
public interface IMassTransitInteropWithResponseEndpoint : IMassTransitInteropEndpoint
{
    Uri? MassTransitReplyUri();
    Uri? TranslateMassTransitToWolverineUri(Uri uri);
}
```

### MassTransitJsonSerializer.cs — Conditional response handling

```csharp
private readonly IMassTransitInteropEndpoint _endpoint;
private readonly IMassTransitInteropWithResponseEndpoint? _responseEndpoint;

public MassTransitJsonSerializer(IMassTransitInteropEndpoint endpoint)
{
    _endpoint = endpoint;
    _responseEndpoint = endpoint as IMassTransitInteropWithResponseEndpoint;
    _destination = endpoint.MassTransitUri()?.ToString();
    _reply = new Lazy<string>(() => _responseEndpoint?.MassTransitReplyUri()?.ToString() ?? string.Empty);
}

public object ReadFromData(Type messageType, Envelope envelope)
{
    var wrappedType = typeof(MassTransitEnvelope<>).MakeGenericType(messageType);
    var mtEnvelope = (IMassTransitEnvelope)_inner.ReadFromData(wrappedType, envelope);
    mtEnvelope.TransferData(envelope);

    if (_responseEndpoint != null)
        envelope.ReplyUri = mapResponseUri(mtEnvelope.ResponseAddress ?? mtEnvelope.SourceAddress);

    return mtEnvelope.Body!;
}
```

### AzureServiceBusTopic.cs — Implement base interface

```csharp
public class AzureServiceBusTopic : AzureServiceBusEndpoint, IMassTransitInteropEndpoint
{
    Uri? IMassTransitInteropEndpoint.MassTransitUri()
        => new Uri($"sb://{Parent.HostName}/{TopicName}");

    internal void UseMassTransitInterop(Action<IMassTransitInterop>? configure = null)
        => customizeMapping((m, _) => m.InteropWithMassTransit(configure));
}
```

### AzureServiceBusSubscription.cs — Same pattern

```csharp
public class AzureServiceBusSubscription : AzureServiceBusEndpoint, IBrokerQueue, IMassTransitInteropEndpoint
{
    Uri? IMassTransitInteropEndpoint.MassTransitUri()
        => new Uri($"sb://{Parent.HostName}/{Topic.TopicName}/subscriptions/{SubscriptionName}");

    internal void UseMassTransitInterop(Action<IMassTransitInterop>? configure = null)
        => customizeMapping((m, _) => m.InteropWithMassTransit(configure));
}
```

### Configuration classes — Expose fluent API

```csharp
// AzureServiceBusTopicSubscriberConfiguration
public AzureServiceBusTopicSubscriberConfiguration UseMassTransitInterop(
    Action<IMassTransitInterop>? configure = null)
{
    add(e => e.UseMassTransitInterop(configure));
    return this;
}

// AzureServiceBusSubscriptionListenerConfiguration (identical pattern)
```

## Backward Compatibility

- `IMassTransitInteropEndpoint` changes from 3 methods to 1 — breaking for custom implementors
- Existing `AzureServiceBusQueue` and `RabbitMqEndpoint` switch to `IMassTransitInteropWithResponseEndpoint` — no behavior change
- All existing `UseMassTransitInterop()` call sites unchanged
- **Zero-break alternative:** Keep old interface intact, add new `IMassTransitInteropPublishEndpoint` with just `MassTransitUri()`. Less clean hierarchy but zero breakage.

## Usage After PR

```csharp
// Topics — now works!
opts.PublishMessage<OrderPlaced>().ToAzureServiceBusTopic("order-placed")
    .UseMassTransitInterop();

// Subscriptions — now works!
opts.ListenToAzureServiceBusSubscription("my-sub")
    .FromTopic("order-placed")
    .UseMassTransitInterop();

// Queues — unchanged
opts.ListenToAzureServiceBusQueue("cancel-order")
    .UseMassTransitInterop();
```
