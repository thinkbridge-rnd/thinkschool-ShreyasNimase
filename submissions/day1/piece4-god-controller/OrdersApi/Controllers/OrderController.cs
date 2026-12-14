using Microsoft.AspNetCore.Mvc;
using OrdersApi.Contracts;
using OrdersApi.Models;
using OrdersApi.Services;

namespace OrdersApi.Controllers;

[Route("api/orders")]
public class OrderController(IOrderService orderService) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType<OrderResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<OrderResponse>> Post([FromBody] CreateOrderRequest? request, CancellationToken cancellationToken)
    {
        if (request is null)
        {
            return BadRequest(new ErrorResponse("Request body is required"));
        }

        var result = await orderService.CreateOrderAsync(request, cancellationToken);
        if (result.Succeeded)
        {
            return StatusCode(StatusCodes.Status201Created, result.Order);
        }

        return result.Failure switch
        {
            OrderFailure.ProductNotFound => NotFound(result.Error),
            OrderFailure.InsufficientStock => Conflict(result.Error),
            _ => BadRequest(result.Error)
        };
    }
}
