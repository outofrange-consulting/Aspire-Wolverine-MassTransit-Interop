using MediatR;
using Microsoft.AspNetCore.Mvc;
using PocWolverine.MassTransitHost.Commands;

namespace PocWolverine.MassTransitHost.Controllers;

[ApiController]
[Route("shipments")]
public class ShipmentsController(IMediator mediator) : ControllerBase
{
    [HttpPost("{id}/ship")]
    public async Task<IActionResult> Ship(Guid id, ShipRequest request, CancellationToken cancellationToken)
    {
        await mediator.Send(new ShipOrderCommand(id, request.TrackingNumber), cancellationToken);
        return Accepted();
    }
}

public record ShipRequest(string TrackingNumber);
