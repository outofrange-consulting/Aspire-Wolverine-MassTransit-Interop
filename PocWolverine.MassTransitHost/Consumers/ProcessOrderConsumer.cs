using MassTransit;
using Microsoft.Extensions.Logging;
using PocWolverine.Contracts;

namespace PocWolverine.MassTransitHost.Consumers;

public class ProcessOrderConsumer(ILogger<ProcessOrderConsumer> logger) : IConsumer<ProcessOrder>
{
    public Task Consume(ConsumeContext<ProcessOrder> context)
    {
        logger.LogInformation(
            "[UC2] ProcessOrder consumed — OrderId: {OrderId}, Instructions: {Instructions}",
            context.Message.OrderId, context.Message.Instructions);
        return Task.CompletedTask;
    }
}
