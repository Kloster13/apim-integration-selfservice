using Entities;
using Entities.Enums;
using Messaging.Dtos.ServiceBusMessages;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using PortalBackend.Tests.TestData;
using PortalWebApi.BackgroundServices;
using static Entities.Enums.StepStatus;

namespace PortalBackend.Tests.UnitTests;

/// <summary>
/// Runs the real retry service with a check interval of a few milliseconds. Each test waits for what it expects with a
/// time limit, so a slow machine makes it slower but not flaky.
/// </summary>
public class OrderDispatchRetryServiceTests
{
  private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(5);

  private readonly OrderServiceHarness h = new();
  private readonly DispatchRetryOptions options = new()
  {
    RetryAfter = TimeSpan.FromMinutes(1),
    CheckInterval = TimeSpan.FromMilliseconds(20)
  };

  private Order UndispatchedOrder()
  {
    var order = TestOrders.ThreePl(OrderStatus.Received, [Received, Received, Received]);
    order.Answers.Add(new OrderAnswer
    {
      QuestionId = QuestionIds.ThreePlEnvironments, QuestionText = "Environments?", Value = "sandbox"
    });
    h.HasOrder(order);
    return order;
  }

  private void UndispatchedOrders(params Guid[] ids) =>
    h.OrderRepo.Setup(r => r.GetIdsOfUndispatchedOrdersAsync(It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
      .ReturnsAsync(ids);

  private async Task RunUntil(Task condition)
  {
    var service = new OrderDispatchRetryService(h.CreateServices().GetRequiredService<IServiceScopeFactory>(),
      Options.Create(options), NullLogger<OrderDispatchRetryService>.Instance);
    await service.StartAsync(CancellationToken.None);
    try
    {
      await condition.WaitAsync(WaitLimit);
    }
    finally
    {
      await service.StopAsync(CancellationToken.None);
    }
  }

  [Fact]
  public async Task UndispatchedOrder_IsSentAndStarted()
  {
    var order = UndispatchedOrder();
    UndispatchedOrders(order.Id);
    var published = new TaskCompletionSource();
    h.Publisher.OnPublished = _ => published.TrySetResult();

    await RunUntil(published.Task);

    var message = Assert.IsType<CreateSubscriptionMessage>(Assert.Single(h.Publisher.Published).Payload);
    Assert.Equal(order.Id, message.OrderId);
    Assert.Equal(OrderStatus.InProgress, order.Status);
  }

  [Fact]
  public async Task OnlyOrdersOlderThanRetryAfter_AreAskedFor()
  {
    var createdBefore = new TaskCompletionSource<DateTimeOffset>();
    h.OrderRepo.Setup(r => r.GetIdsOfUndispatchedOrdersAsync(It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
      .Callback((DateTimeOffset c, CancellationToken _) => createdBefore.TrySetResult(c))
      .ReturnsAsync([]);
    var started = DateTimeOffset.UtcNow;

    await RunUntil(createdBefore.Task);

    var asked = await createdBefore.Task;
    Assert.InRange(asked, started - options.RetryAfter - TimeSpan.FromSeconds(1), DateTimeOffset.UtcNow - options.RetryAfter);
  }

  [Fact]
  public async Task PublishFailure_DoesNotStopTheNextOrder()
  {
    var first = UndispatchedOrder();
    var second = UndispatchedOrder();
    UndispatchedOrders(first.Id, second.Id);
    h.Publisher.FailWhen = m => ((CreateSubscriptionMessage)m.Payload!).OrderId == first.Id
      ? new InvalidOperationException("Service Bus is down")
      : null;
    var secondPublished = new TaskCompletionSource();
    h.Publisher.OnPublished = m =>
    {
      if (((CreateSubscriptionMessage)m.Payload!).OrderId == second.Id)
        secondPublished.TrySetResult();
    };

    await RunUntil(secondPublished.Task);

    Assert.Equal(OrderStatus.Received, first.Status); // tried again in the next check
    Assert.Equal(OrderStatus.InProgress, second.Status);
  }

  [Fact]
  public async Task FailedCheck_IsRetriedOnTheNextTick()
  {
    var order = UndispatchedOrder();
    var calls = 0;
    h.OrderRepo.Setup(r => r.GetIdsOfUndispatchedOrdersAsync(It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
      .Returns(() => Interlocked.Increment(ref calls) == 1
        ? Task.FromException<IReadOnlyList<Guid>>(new TimeoutException("Database unavailable"))
        : Task.FromResult<IReadOnlyList<Guid>>([order.Id]));
    var published = new TaskCompletionSource();
    h.Publisher.OnPublished = _ => published.TrySetResult();

    await RunUntil(published.Task);

    Assert.Equal(OrderStatus.InProgress, order.Status);
  }

  [Fact]
  public async Task NoUndispatchedOrders_PublishesNothing()
  {
    var checks = 0;
    var checkedTwice = new TaskCompletionSource();
    h.OrderRepo.Setup(r => r.GetIdsOfUndispatchedOrdersAsync(It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
      .ReturnsAsync(() =>
      {
        if (Interlocked.Increment(ref checks) >= 2)
          checkedTwice.TrySetResult();
        return [];
      });

    await RunUntil(checkedTwice.Task);

    Assert.Empty(h.Publisher.Published);
  }
}
