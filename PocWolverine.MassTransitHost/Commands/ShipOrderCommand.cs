using MediatR;

namespace PocWolverine.MassTransitHost.Commands;

public record ShipOrderCommand(Guid OrderId, string TrackingNumber) : IRequest;
