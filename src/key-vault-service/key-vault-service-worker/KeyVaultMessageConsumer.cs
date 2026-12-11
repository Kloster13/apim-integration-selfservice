using Azure.Messaging.ServiceBus;
using Messaging;
using Messaging.Dtos.ServiceBusMessages;
using Messaging.ServiceBusUtils;
using Microsoft.Extensions.Options;

namespace key_vault_service_worker;

public class KeyVaultMessageConsumer(
  ServiceBusClient client,
  IOptions<ServiceBusOptions> options,
  IServiceScopeFactory scopeFactory,
  ILogger<KeyVaultMessageConsumer> logger) : BackgroundService
{
  private ServiceBusProcessor? processor;

  protected override async Task ExecuteAsync(CancellationToken ct)
  {
    processor = client.CreateProcessor(
      options.Value.Topics["sbt-selfservice"].Name,
      options.Value.Topics["sbt-selfservice"].Subscriptions["key-vault-service"],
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
    var handler = scope.ServiceProvider.GetRequiredService<KeyVaultHandler>(); 

    switch (messageType)
    {
      case ServiceBusPublisher.EventTypes.RegisterPartnerTags:
        var message = args.Message.Body.ToObjectFromJson<RegisterPartnerTagsMessage>();
        if (message is null)
        {
          await args.DeadLetterMessageAsync(args.Message, "InvalidPayload", "Body is not a RegisterPartnerTagsMessage",
            args.CancellationToken);
          return;
        }

        try
        {
          await handler.HandleTagRegistrationAsync(message, args.Message.DeliveryCount, args.CancellationToken);
        }
        catch (TransientStepException)
        {
          // Already logged by the handler. Abandoning makes Service Bus deliver the message again.
          await args.AbandonMessageAsync(args.Message, cancellationToken: args.CancellationToken);
          return;
        }

        break;
      default:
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
