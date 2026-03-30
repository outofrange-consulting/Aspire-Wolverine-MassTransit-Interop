using MassTransit;
using Microsoft.Extensions.Logging;
using PocWolverine.Contracts;

namespace PocWolverine.MassTransitHost.Consumers;

public class OrderPlacedConsumer(ILogger<OrderPlacedConsumer> logger) : IConsumer<OrderPlaced>
{
    public Task Consume(ConsumeContext<OrderPlaced> context)
    {
        logger.LogInformation(
            "[UC1] OrderPlaced consumed — OrderId: {OrderId}, ProductCode: {ProductCode}, Quantity: {Quantity}",
            context.Message.OrderId, context.Message.ProductCode, context.Message.Quantity);
        return Task.CompletedTask;
    }
}
