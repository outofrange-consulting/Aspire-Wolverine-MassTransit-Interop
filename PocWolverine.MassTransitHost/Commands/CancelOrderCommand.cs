using MediatR;

namespace PocWolverine.MassTransitHost.Commands;

public record CancelOrderCommand(Guid OrderId, string Reason) : IRequest;
