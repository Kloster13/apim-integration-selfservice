using Microsoft.AspNetCore.Mvc;
using Services;
using Services.Dtos;

namespace PortalWebApi.Controllers;

[ApiController]
[Route("api/orders")]
public class OrderController(OrderService orderService) : ControllerBase
{
  
  [HttpPost]
  public async Task<IActionResult> CreateNewWorldOrder([FromBody] QuestionsWithAnswersRequest request,
    CancellationToken ct)
  {
    var toReturn = await orderService.CreateOrder(request, ct);
    return Ok(toReturn);
  }
}
