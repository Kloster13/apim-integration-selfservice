using Microsoft.Extensions.Options;
using Services;

namespace PortalWebApi.BackgroundServices;

public class DispatchRetryOptions
{
  /// <summary>How old an order must be before its first command is sent again, so orders being created are left alone.</summary>
  public TimeSpan RetryAfter { get; set; } = TimeSpan.FromMinutes(1);

  /// <summary>How often orders are checked.</summary>
  public TimeSpan CheckInterval { get; set; } = TimeSpan.FromMinutes(1);
}

/// <summary>
/// Sends the first command again for orders that were saved but never started, for example because Service Bus was
/// down when the order was placed. The partner got the order id, so the order must start once Service Bus is back.
/// An order that still has not started after the step timeout is failed by <see cref="StepTimeoutWatchdog"/>.
/// </summary>
public class OrderDispatchRetryService(
  IServiceScopeFactory scopeFactory,
  IOptions<DispatchRetryOptions> options,
  ILogger<OrderDispatchRetryService> logger) : BackgroundService
{
  protected override async Task ExecuteAsync(CancellationToken ct)
  {
    var settings = options.Value;

    using var timer = new PeriodicTimer(settings.CheckInterval);
    do
    {
      try
      {
        await RetryAsync(settings.RetryAfter, ct);
      }
      catch (Exception e) when (e is not OperationCanceledException)
      {
        logger.LogError(e, "Checking for orders that were not started failed. Trying again in {Interval}",
          settings.CheckInterval);
      }
    } while (await timer.WaitForNextTickAsync(ct));
  }

  private async Task RetryAsync(TimeSpan retryAfter, CancellationToken ct)
  {
    IReadOnlyList<Guid> orderIds;
    using (var scope = scopeFactory.CreateScope())
      orderIds = await scope.ServiceProvider.GetRequiredService<OrderService>()
        .GetUndispatchedOrderIdsAsync(DateTimeOffset.UtcNow - retryAfter, ct);

    foreach (var orderId in orderIds)
    {
      // One scope per order, so a failure on one order leaves nothing behind in the context for the next.
      using var scope = scopeFactory.CreateScope();
      try
      {
        if (await scope.ServiceProvider.GetRequiredService<OrderService>().DispatchFirstStepAsync(orderId, ct))
          logger.LogWarning("Order {OrderId} was not started when it was placed. Its first command was sent again",
            orderId);
      }
      catch (Exception e) when (e is not OperationCanceledException)
      {
        logger.LogError(e, "Order {OrderId}: sending its first command again failed. Trying again in the next check",
          orderId);
      }
    }
  }
}
