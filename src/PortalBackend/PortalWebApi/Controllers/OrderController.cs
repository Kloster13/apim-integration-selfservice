using Azure.Messaging.ServiceBus;
using Messaging.ServiceBusUtils;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Services;
using Services.Dtos;

namespace PortalWebApi.Controllers;

[ApiController]
[Route("api/orders")]
public class OrderController(OrderService orderService) : ControllerBase
{
  /// <summary>Creates an order from the answers and returns its id.</summary>
  [HttpPost]
  public async Task<IActionResult> CreteNewOrder([FromBody] CreateOrderRequest request,
    CancellationToken ct)
  {
    var toReturn = await orderService.CreateOrderAsync(request, ct);
    return Ok(toReturn);
  }

  /// <summary>Returns the status of the orders placed by <paramref name="requestedBy"/>.</summary>
  [HttpGet]
  public async Task<IActionResult> GetOrderStatus([FromQuery] string? requestedBy)
  {
    var toReturn = await orderService.GetOrderStatusAsync(requestedBy);
    return Ok(toReturn);
  }
}
