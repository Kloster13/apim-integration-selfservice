using Messaging;
using Messaging.Contracts;
using Microsoft.Extensions.Options;
using Services;

namespace PortalWebApi.BackgroundServices;

public class StepTimeoutOptions
{
  /// <summary>How long the current step of an order may go without an answer before the order is failed.</summary>
  public TimeSpan StepTimeout { get; set; } = TimeSpan.FromMinutes(15);

  /// <summary>How often orders are checked.</summary>
  public TimeSpan CheckInterval { get; set; } = TimeSpan.FromMinutes(1);
}

/// <summary>
/// Fails orders whose current step never reports back, for example because the worker is down, its answer was
/// dead-lettered, or the next command was never published.
/// </summary>
public class StepTimeoutWatchdog(
  IServiceScopeFactory scopeFactory,
  IOrderMessagePublisher publisher,
  IOptions<StepTimeoutOptions> options,
  ILogger<StepTimeoutWatchdog> logger) : BackgroundService
{
  protected override async Task ExecuteAsync(CancellationToken ct)
  {
    var settings = options.Value;

    // The first check comes one step timeout after startup.
    await Task.Delay(settings.StepTimeout, ct);

    using var timer = new PeriodicTimer(settings.CheckInterval);
    do
    {
      try
      {
        await CheckAsync(settings.StepTimeout, ct);
      }
      catch (Exception e) when (e is not OperationCanceledException)
      {
        logger.LogError(e, "Checking for timed out orders failed. Trying again in {Interval}", settings.CheckInterval);
      }
    } while (await timer.WaitForNextTickAsync(ct));
  }

  private async Task CheckAsync(TimeSpan stepTimeout, CancellationToken ct)
  {
    var cutoff = DateTimeOffset.UtcNow - stepTimeout;

    IReadOnlyList<Guid> orderIds;
    using (var scope = scopeFactory.CreateScope())
      orderIds = await scope.ServiceProvider.GetRequiredService<OrderService>().GetIdleOrderIdsAsync(cutoff, ct);

    foreach (var orderId in orderIds)
    {
      using var scope = scopeFactory.CreateScope();
      var failed = await scope.ServiceProvider.GetRequiredService<OrderService>()
        .FailIfTimedOutAsync(orderId, cutoff, ct);
      if (failed is null)
        continue;

      logger.LogWarning("Order {OrderId}: step {Step} did not report back within {Timeout} and is marked as failed",
        orderId, failed.ServiceName, stepTimeout);

      try
      {
        await publisher.PublishAsync(ServiceBusPublisher.EventTypes.OrderFailed, failed,
          $"{orderId}-{ServiceBusPublisher.EventTypes.OrderFailed}", ct: ct);
      }
      catch (Exception e) when (e is not OperationCanceledException)
      {
        logger.LogError(e, "Order {OrderId}: timed out, but publishing OrderFailed failed", orderId);
      }
    }
  }
}
