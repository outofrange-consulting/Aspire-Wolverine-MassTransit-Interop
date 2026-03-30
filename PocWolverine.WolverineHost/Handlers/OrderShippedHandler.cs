using Microsoft.Extensions.Logging;
using PocWolverine.Contracts;

namespace PocWolverine.WolverineHost.Handlers;

public static class OrderShippedHandler
{
    public static void Handle(OrderShipped message, ILogger logger)
    {
        logger.LogInformation(
            "[UC3] OrderShipped received — OrderId: {OrderId}, TrackingNumber: {TrackingNumber}",
            message.OrderId, message.TrackingNumber);
    }
}
