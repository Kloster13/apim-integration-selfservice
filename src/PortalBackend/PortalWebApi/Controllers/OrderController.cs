using Azure.Messaging.ServiceBus;
using Microsoft.AspNetCore.Mvc;
using Services;
using Services.Dtos;

namespace PortalWebApi.Controllers;

[ApiController]
[Route("api/orders")]
public class OrderController(OrderService orderService) : ControllerBase
{
  [HttpPost]
  public async Task<IActionResult> CreteNewOrder([FromBody] QuestionsWithAnswersRequest request,
    CancellationToken ct)
  {
    var toReturn = await orderService.CreateOrder(request, ct);
    return Ok(toReturn);
  }

  [HttpGet]
  public async Task<IResult> PeekServiceBus()
  {
    await using var client =
      new ServiceBusClient(
        "Endpoint=sb://localhost;SharedAccessKeyName=RootManageSharedAccessKey;SharedAccessKey=SAS_KEY_VALUE;UseDevelopmentEmulator=true;");
    var receiver = client.CreateReceiver("order-created", "order-processor");

    var messages = await receiver.PeekMessagesAsync(maxMessages: 10);
    foreach (var m in messages)
      Console.WriteLine($"your mother is a nice lady| {m.Subject} | {m.Body}");
    return Results.Ok();
  }
}
