using Contracts.RepositoryContracts;
using Entities;
using Entities.Enums;
using Messaging;
using Messaging.Contracts;
using Messaging.Dtos.ServiceBusMessages;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using PortalBackend.Tests.TestData;
using PortalWebApi.BackgroundServices;
using Services;
using static Entities.Enums.StepStatus;

namespace PortalBackend.Tests.UnitTests;

/// <summary>
/// Runs the real watchdog with a timeout of a few milliseconds. Each test waits for what it expects with a time limit,
/// so a slow machine makes it slower but not flaky.
/// </summary>
public class StepTimeoutWatchdogTests
{
  private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(5);

  private readonly OrderServiceHarness h = new();
  private readonly StepTimeoutOptions options = new()
  {
    StepTimeout = TimeSpan.FromMilliseconds(10),
    CheckInterval = TimeSpan.FromMilliseconds(20)
  };

  private StepTimeoutWatchdog CreateWatchdog()
  {
    var services = new ServiceCollection()
      .AddSingleton(h.OrderRepo.Object)
      .AddSingleton(h.IntegrationRepo.Object)
      .AddSingleton(h.Uow.Object)
      .AddSingleton(h.Publisher.Object)
      .AddScoped<FlowService>()
      .AddScoped<OrderService>()
      .BuildServiceProvider();

    return new StepTimeoutWatchdog(services.GetRequiredService<IServiceScopeFactory>(), h.Publisher.Object,
      Options.Create(options), NullLogger<StepTimeoutWatchdog>.Instance);
  }

  private Order StuckOrder()
  {
    var order = TestOrders.ThreePl(OrderStatus.InProgress, [InProgress, Received, Received],
      DateTimeOffset.UtcNow.AddHours(-1));
    h.HasOrder(order);
    return order;
  }

  private void IdleOrders(params Guid[] ids) =>
    h.OrderRepo.Setup(r => r.GetIdsOfActiveOrdersIdleSinceAsync(It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
      .ReturnsAsync(ids);

  private async Task RunUntil(Task condition)
  {
    var watchdog = CreateWatchdog();
    await watchdog.StartAsync(CancellationToken.None);
    try
    {
      await condition.WaitAsync(WaitLimit);
    }
    finally
    {
      await watchdog.StopAsync(CancellationToken.None);
    }
  }

  [Fact]
  public async Task StuckOrder_IsFailedAndOrderFailedIsPublished()
  {
    var order = StuckOrder();
    IdleOrders(order.Id);
    var published = new TaskCompletionSource();
    h.Publisher.OnPublished = _ => published.TrySetResult();

    await RunUntil(published.Task);

    var message = Assert.Single(h.Publisher.Published);
    Assert.Equal(ServiceBusPublisher.EventTypes.OrderFailed, message.EventType);
    Assert.Equal($"{order.Id}-OrderFailed", message.MessageId);
    var failed = Assert.IsType<OrderFailedMessage>(message.Payload);
    Assert.Equal(OrderStepCatalog.Apim, failed.ServiceName);
    Assert.Equal(StepErrorCodes.Timeout, failed.ErrorCode);
    Assert.Equal(OrderStatus.Failed, order.Status);
  }

  [Fact]
  public async Task PublishFailure_DoesNotStopTheNextOrder()
  {
    var first = StuckOrder();
    var second = StuckOrder();
    IdleOrders(first.Id, second.Id);
    h.Publisher.FailWhen = m => ((OrderFailedMessage)m.Payload!).OrderId == first.Id
      ? new InvalidOperationException("Service Bus is down")
      : null;
    var secondPublished = new TaskCompletionSource();
    h.Publisher.OnPublished = m =>
    {
      if (((OrderFailedMessage)m.Payload!).OrderId == second.Id)
        secondPublished.TrySetResult();
    };

    await RunUntil(secondPublished.Task);

    // The first order stays failed in the database, even though its notification was lost.
    Assert.Equal(OrderStatus.Failed, first.Status);
    Assert.Equal(OrderStatus.Failed, second.Status);
  }

  [Fact]
  public async Task FailedCheck_IsRetriedOnTheNextTick()
  {
    var order = StuckOrder();
    var calls = 0;
    h.OrderRepo.Setup(r => r.GetIdsOfActiveOrdersIdleSinceAsync(It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
      .Returns(() => ++calls == 1
        ? Task.FromException<IReadOnlyList<Guid>>(new TimeoutException("Database unavailable"))
        : Task.FromResult<IReadOnlyList<Guid>>([order.Id]));
    var published = new TaskCompletionSource();
    h.Publisher.OnPublished = _ => published.TrySetResult();

    await RunUntil(published.Task);

    Assert.Equal(OrderStatus.Failed, order.Status);
  }

  [Fact]
  public async Task NoIdleOrders_PublishesNothing()
  {
    var checks = 0;
    var checkedTwice = new TaskCompletionSource();
    h.OrderRepo.Setup(r => r.GetIdsOfActiveOrdersIdleSinceAsync(It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
      .ReturnsAsync(() =>
      {
        if (Interlocked.Increment(ref checks) >= 2)
          checkedTwice.TrySetResult();
        return [];
      });

    await RunUntil(checkedTwice.Task);

    Assert.Empty(h.Publisher.Published);
  }

  [Fact]
  public async Task CutoffIsNowMinusTheStepTimeout()
  {
    options.StepTimeout = TimeSpan.FromMilliseconds(50);
    var cutoff = new TaskCompletionSource<DateTimeOffset>();
    h.OrderRepo.Setup(r => r.GetIdsOfActiveOrdersIdleSinceAsync(It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
      .Callback((DateTimeOffset c, CancellationToken _) => cutoff.TrySetResult(c))
      .ReturnsAsync([]);
    var started = DateTimeOffset.UtcNow;

    await RunUntil(cutoff.Task);

    // The first check runs one step timeout after the start, so the cutoff is at or after the start time.
    Assert.InRange(await cutoff.Task, started - TimeSpan.FromMilliseconds(5), DateTimeOffset.UtcNow);
  }
}
