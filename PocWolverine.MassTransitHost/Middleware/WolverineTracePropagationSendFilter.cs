using System.Diagnostics;
using MassTransit;

namespace PocWolverine.MassTransitHost.Middleware;

/// <summary>
/// Adds the <c>parent-id</c> header to outgoing messages so Wolverine consumers
/// can continue the distributed trace.
/// </summary>
public class WolverineTracePropagationSendFilter<T> : IFilter<SendContext<T>> where T : class
{
    public Task Send(SendContext<T> context, IPipe<SendContext<T>> next)
    {
        if (Activity.Current?.Id is { } activityId)
            context.Headers.Set("parent-id", activityId);

        return next.Send(context);
    }

    public void Probe(ProbeContext context)
        => context.CreateFilterScope("wolverine-trace-propagation");
}
