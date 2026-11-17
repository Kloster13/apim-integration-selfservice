using Azure.Messaging.ServiceBus;
using Messaging;
using Messaging.Dtos;
using Messaging.Dtos.ServiceBusMessages;
using Messaging.ServiceBusUtils;
using Microsoft.Extensions.Options;

namespace apim_service;

public class ApimMessageConsumer(
  ServiceBusClient client,
  IOptions<ServiceBusOptions> options,
  IServiceScopeFactory scopeFactory,
  ILogger<ApimMessageConsumer> logger) : BackgroundService
{
  private ServiceBusProcessor? processor;

  protected override async Task ExecuteAsync(CancellationToken ct)
  {
    processor = client.CreateProcessor(
      options.Value.Topics["sbt-selfservice"].Name,
      options.Value.Topics["sbt-selfservice"].Subscriptions["apim-service"],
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
    var messageType = args.Message.ApplicationProperties[ServiceBusPublisher.MessageProperties.EventType] as string;

    using var scope = scopeFactory.CreateScope();
    var handler = scope.ServiceProvider.GetRequiredService<SubscriptionHandler>();

    switch (messageType)
    {
      case ServiceBusPublisher.EventTypes.CreateSubscription:
        await handler.HandleCreateSubscriptionAsync(args.Message.Body.ToObjectFromJson<CreateSubscriptionMessage>(),
          args.CancellationToken);
        break;
      default:
        await args.DeadLetterMessageAsync(args.Message, "UnknownEventType", messageType, args.CancellationToken);
        break;
    }
    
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
