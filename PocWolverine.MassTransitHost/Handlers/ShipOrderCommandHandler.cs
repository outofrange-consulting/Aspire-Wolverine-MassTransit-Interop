using MassTransit;
using MediatR;
using PocWolverine.Contracts;
using PocWolverine.MassTransitHost.Commands;

namespace PocWolverine.MassTransitHost.Handlers;

public class ShipOrderCommandHandler(IPublishEndpoint publishEndpoint) : IRequestHandler<ShipOrderCommand>
{
    public Task Handle(ShipOrderCommand request, CancellationToken cancellationToken)
        => publishEndpoint.Publish(
            new OrderShipped(request.OrderId, request.TrackingNumber),
            cancellationToken);
}
