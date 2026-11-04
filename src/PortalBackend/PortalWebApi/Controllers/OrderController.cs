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
  [HttpPost]
  public async Task<IActionResult> CreteNewOrder([FromBody] QuestionsWithAnswersRequest request,
    CancellationToken ct)
  {
    var toReturn = await orderService.CreateOrder(request, ct);
    return Ok(toReturn);
  }

  [HttpGet]
  public async Task<IResult> PeekServiceBus(IOptions<ServiceBusOptions> options)
  {
    await using var client =
      new ServiceBusClient(
        options.Value.ConnectionString);
    var receiver = client.CreateReceiver(options.Value.Topics["OrderCreated"].Name,
      options.Value.Topics["OrderCreated"].Subscription);

    var messages = await receiver.PeekMessagesAsync(maxMessages: 10);
    foreach (var m in messages)
      Console.WriteLine($"Hello there | {m.Subject} | {m.Body}");
    return Results.Ok();
  }
}
