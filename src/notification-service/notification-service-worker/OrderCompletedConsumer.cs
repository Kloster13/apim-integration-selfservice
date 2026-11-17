using Azure.Messaging.ServiceBus;
using Messaging.Dtos;
using Messaging.Dtos.ServiceBusMessages;
using Messaging.ServiceBusUtils;
using Microsoft.Extensions.Options;

namespace notification_service_worker;

public class OrderCompletedConsumer
(
  ServiceBusClient client,
  IOptions<ServiceBusOptions> options,
  IServiceScopeFactory scopeFactory,
  ILogger<OrderCompletedConsumer> logger) : BackgroundService
{
  private ServiceBusProcessor? processor;

  protected override async Task ExecuteAsync(CancellationToken ct)
  {
    processor = client.CreateProcessor(
      options.Value.Topics["sbt-selfservice"].Name,
      options.Value.Topics["sbt-selfservice"].Subscriptions["notification-service"],
      new ServiceBusProcessorOptions
      {
        AutoCompleteMessages = false,
        MaxConcurrentCalls = 1
      });

    processor.ProcessMessageAsync += HandleMessageAsync;
    processor.ProcessErrorAsync += HandleErrorAsync;

    await processor.StartProcessingAsync(ct);
  }

  private async Task HandleMessageAsync(ProcessMessageEventArgs args)
  {
    var message = args.Message.Body.ToObjectFromJson<OrderCompletedMessage>();

    using var scope = scopeFactory.CreateScope();
    var handler = scope.ServiceProvider.GetRequiredService<OrderCompletedHandler>();

    await handler.HandleAsync(message, args.CancellationToken);

    await args.CompleteMessageAsync(args.Message);
  }

  private Task HandleErrorAsync(ProcessErrorEventArgs args)
  {
    logger.LogError(args.Exception, "Service Bus error from {Source}", args.ErrorSource);
    return Task.CompletedTask;
  }

  public override async Task StopAsync(CancellationToken ct)
  {
    if (processor is not null)
      await processor.StopProcessingAsync(ct);
    await base.StopAsync(ct);
  }
}
