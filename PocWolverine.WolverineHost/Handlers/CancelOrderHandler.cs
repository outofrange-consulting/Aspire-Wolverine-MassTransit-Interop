using Microsoft.Extensions.Logging;
using PocWolverine.Contracts;

namespace PocWolverine.WolverineHost.Handlers;

public static class CancelOrderHandler
{
    public static void Handle(CancelOrder message, ILogger logger)
    {
        logger.LogInformation(
            "[UC4] CancelOrder received — OrderId: {OrderId}, Reason: {Reason}",
            message.OrderId, message.Reason);
    }
}
