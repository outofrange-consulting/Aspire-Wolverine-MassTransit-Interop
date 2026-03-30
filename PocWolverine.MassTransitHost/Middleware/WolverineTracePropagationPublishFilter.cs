using System.Diagnostics;
using MassTransit;

namespace PocWolverine.MassTransitHost.Middleware;

/// <summary>
/// Adds the <c>parent-id</c> header to published messages so Wolverine subscribers
/// can continue the distributed trace.
/// </summary>
public class WolverineTracePropagationPublishFilter<T> : IFilter<PublishContext<T>> where T : class
{
    public Task Send(PublishContext<T> context, IPipe<PublishContext<T>> next)
    {
        if (Activity.Current?.Id is { } activityId)
            context.Headers.Set("parent-id", activityId);

        return next.Send(context);
    }

    public void Probe(ProbeContext context)
        => context.CreateFilterScope("wolverine-trace-propagation");
}
