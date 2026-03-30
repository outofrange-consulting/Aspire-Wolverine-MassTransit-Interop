using System.Diagnostics;
using PocWolverine.Contracts;
using Wolverine;
using Wolverine.Http;

namespace PocWolverine.WolverineHost.Endpoints;

public static class OrderEndpoints
{
    // UC1: POST /orders → publishes OrderPlaced to topic order-placed via outbox
    [WolverinePost("/orders")]
    public static async Task<CreationResponse> Post(CreateOrderRequest request, IMessageBus bus)
    {
        var orderId = Guid.NewGuid();
        await bus.PublishAsync(
            new OrderPlaced(orderId, request.ProductCode, request.Quantity),
            new DeliveryOptions().WithTraceHeader());
        return new CreationResponse($"/orders/{orderId}");
    }

    // UC2: POST /orders/{id}/process → sends ProcessOrder to queue process-order via outbox
    [WolverinePost("/orders/{id}/process")]
    public static async Task<AcceptResponse> Process(Guid id, ProcessOrderRequest request, IMessageBus bus)
    {
        await bus.SendAsync(
            new ProcessOrder(id, request.Instructions),
            new DeliveryOptions().WithTraceHeader());
        return new AcceptResponse($"/orders/{id}");
    }
}

internal static class DeliveryOptionsExtensions
{
    /// <summary>
    /// Adds MT-Activity-Id header so MassTransit consumers can continue the trace.
    /// </summary>
    public static DeliveryOptions WithTraceHeader(this DeliveryOptions options)
    {
        if (Activity.Current?.Id is { } id)
            options.WithHeader("MT-Activity-Id", id);
        return options;
    }
}

public record CreateOrderRequest(string ProductCode, int Quantity);
public record ProcessOrderRequest(string Instructions);
