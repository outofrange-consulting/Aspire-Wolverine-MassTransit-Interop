using MassTransit;
using MediatR;
using PocWolverine.Contracts;
using PocWolverine.MassTransitHost.Commands;

namespace PocWolverine.MassTransitHost.Handlers;

public class CancelOrderCommandHandler(ISendEndpointProvider sendEndpointProvider) : IRequestHandler<CancelOrderCommand>
{
    private static readonly Uri CancelOrderEndpoint = new($"queue:{QueueNames.CancelOrder}");

    public async Task Handle(CancelOrderCommand request, CancellationToken cancellationToken)
    {
        var endpoint = await sendEndpointProvider.GetSendEndpoint(CancelOrderEndpoint);
        await endpoint.Send(new CancelOrder(request.OrderId, request.Reason), cancellationToken);
    }
}
