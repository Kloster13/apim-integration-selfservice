using Azure.Messaging.ServiceBus;
using Messaging;
using Messaging.Dtos;
using Messaging.Dtos.ServiceBusMessages;
using Messaging.ServiceBusUtils;
using Microsoft.Extensions.Options;

namespace notification_service_worker;

public class OrderEndedConsumer(
  ServiceBusClient client,
  IOptions<ServiceBusOptions> options,
  IServiceScopeFactory scopeFactory,
  ILogger<OrderEndedConsumer> logger) : BackgroundService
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
    args.Message.ApplicationProperties.TryGetValue(ServiceBusPublisher.MessageProperties.EventType, out var rawType);
    var messageType = rawType as string;

    using var scope = scopeFactory.CreateScope();

    switch (messageType)
    {
      case ServiceBusPublisher.EventTypes.OrderFailed:
      {
        var message = args.Message.Body.ToObjectFromJson<OrderFailedMessage>();
        if (message is null)
        {
          await args.DeadLetterMessageAsync(args.Message, "InvalidPayload", "Body is not an OrderFailedMessage",
            args.CancellationToken);
          return;
        }

        var handler = scope.ServiceProvider.GetRequiredService<OrderFailedHandler>();
        await handler.HandleAsync(message, args.CancellationToken);
        break;
      }
      case ServiceBusPublisher.EventTypes.OrderCompleted:
      {
        var message = args.Message.Body.ToObjectFromJson<OrderCompletedMessage>();
        if (message is null)
        {
          await args.DeadLetterMessageAsync(args.Message, "InvalidPayload", "Body is not an OrderCompletedMessage",
            args.CancellationToken);
          return;
        }

        var handler = scope.ServiceProvider.GetRequiredService<OrderCompletedHandler>();
        await handler.HandleAsync(message, args.CancellationToken);
        break;
      }
      default:
        logger.LogWarning("Unknown event type {EventType} on message {MessageId}", messageType, args.Message.MessageId);
        await args.DeadLetterMessageAsync(args.Message, "UnknownEventType", messageType, args.CancellationToken);
        return;
    }

    await args.CompleteMessageAsync(args.Message);
  }

  private Task HandleErrorAsync(ProcessErrorEventArgs args)
  {
    logger.LogError(args.Exception, "Service Bus error from {Source}", args.ErrorSource);
    return Task.CompletedTask;
  }

  /// <summary>Stops the Service Bus processor and the service.</summary>
  /// <summary>Stops the Service Bus processor and the service.</summary>
  public override async Task StopAsync(CancellationToken ct)
  {
    if (processor is not null)
      await processor.StopProcessingAsync(ct);
    await base.StopAsync(ct);
  }
}
