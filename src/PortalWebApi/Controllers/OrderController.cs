using Microsoft.AspNetCore.Mvc;
using Services;

namespace PortalWebApi.Controllers;

[ApiController]
[Route("api/orders")]
public class OrderController(OrderService orderService) : ControllerBase
{
  private readonly OrderService orderService = orderService;
  
}
