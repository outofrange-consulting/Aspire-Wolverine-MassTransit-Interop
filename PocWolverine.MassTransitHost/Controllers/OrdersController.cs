using MediatR;
using Microsoft.AspNetCore.Mvc;
using PocWolverine.MassTransitHost.Commands;

namespace PocWolverine.MassTransitHost.Controllers;

[ApiController]
[Route("orders")]
public class OrdersController(IMediator mediator) : ControllerBase
{
    [HttpPost("{id}/cancel")]
    public async Task<IActionResult> Cancel(Guid id, CancelRequest request, CancellationToken cancellationToken)
    {
        await mediator.Send(new CancelOrderCommand(id, request.Reason), cancellationToken);
        return Accepted();
    }
}

public record CancelRequest(string Reason);
