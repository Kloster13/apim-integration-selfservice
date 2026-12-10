using Contracts.Exceptions;
using Entities;
using Entities.Enums;
using Messaging;
using Messaging.Dtos;
using Messaging.Dtos.StepResults;
using Moq;
using PortalBackend.Tests.TestData;
using Services;
using static Entities.Enums.StepStatus;

namespace PortalBackend.Tests.UnitTests;

public class OrderServiceTimeoutTests
{
  private readonly OrderServiceHarness h = new();
  private static readonly DateTimeOffset Cutoff = DateTimeOffset.UtcNow.AddMinutes(-15);
  private static readonly DateTimeOffset LongAgo = Cutoff.AddHours(-1);

  private Order Given(OrderStatus status, StepStatus[] steps, DateTimeOffset? updatedAt = null)
  {
    var order = TestOrders.ThreePl(status, steps, updatedAt ?? LongAgo);
    h.HasOrder(order);
    return order;
  }

  // ---------- timing out ----------

  [Fact]
  public async Task StuckStep_FailsTheStepAndTheOrder()
  {
    var order = Given(OrderStatus.InProgress, [InProgress, Received, Received]);

    var failed = await h.Orders.FailIfTimedOutAsync(order.Id, Cutoff);

    Assert.NotNull(failed);
    Assert.Equal(order.Id, failed.OrderId);
    Assert.Equal(TestOrders.RequestedBy, failed.RequestedBy);
    Assert.Equal(OrderStepCatalog.Apim, failed.ServiceName);
    Assert.Equal(StepErrorCodes.Timeout, failed.ErrorCode);
    Assert.Equal(StepErrorMessages.Timeout, failed.UserMessage);

    var step = order.Step(OrderStepCatalog.Apim);
    Assert.Equal(Failed, step.Status);
    Assert.Equal(StepErrorCodes.Timeout, step.ErrorCode);
    Assert.Equal(StepErrorMessages.Timeout, step.UserMessage);
    Assert.True(step.UpdatedAt > Cutoff);
    Assert.Equal(OrderStatus.Failed, order.Status);
    Assert.Equal(Received, order.Step(OrderStepCatalog.EntraId).Status);
    Assert.Equal(1, h.Saves);
  }

  [Fact]
  public async Task CurrentStep_IsTheFirstThatHasNotEnded()
  {
    var order = Given(OrderStatus.InProgress, [Completed, InProgress, Received]);

    var failed = await h.Orders.FailIfTimedOutAsync(order.Id, Cutoff);

    Assert.Equal(OrderStepCatalog.EntraId, failed?.ServiceName);
    Assert.Equal(Completed, order.Step(OrderStepCatalog.Apim).Status);
    Assert.Equal(Failed, order.Step(OrderStepCatalog.EntraId).Status);
  }

  [Fact]
  public async Task FirstCommandNeverPublished_IsTimedOutToo()
  {
    var order = Given(OrderStatus.Received, [Received, Received, Received]);

    var failed = await h.Orders.FailIfTimedOutAsync(order.Id, Cutoff);

    Assert.Equal(OrderStepCatalog.Apim, failed?.ServiceName);
    Assert.Equal(OrderStatus.Failed, order.Status);
  }

  // ---------- not timed out ----------

  [Fact]
  public async Task RecentlyUpdatedStep_IsLeftAlone()
  {
    var order = Given(OrderStatus.InProgress, [InProgress, Received, Received], DateTimeOffset.UtcNow);

    Assert.Null(await h.Orders.FailIfTimedOutAsync(order.Id, Cutoff));
    Assert.Equal(InProgress, order.Step(OrderStepCatalog.Apim).Status);
    Assert.Equal(0, h.Saves);
  }

  [Theory]
  [InlineData(OrderStatus.Completed)]
  [InlineData(OrderStatus.Failed)]
  public async Task EndedOrder_IsLeftAlone(OrderStatus status)
  {
    var order = Given(status, [Completed, Completed, Completed]);

    Assert.Null(await h.Orders.FailIfTimedOutAsync(order.Id, Cutoff));
    Assert.Equal(0, h.Saves);
  }

  [Fact]
  public async Task UnknownOrder_IsLeftAlone()
  {
    Assert.Null(await h.Orders.FailIfTimedOutAsync(Guid.NewGuid(), Cutoff));
  }

  [Fact]
  public async Task ConflictOnSave_MeansTheWorkerAnsweredFirst()
  {
    var order = Given(OrderStatus.InProgress, [InProgress, Received, Received]);
    h.FailSave = _ => OrderServiceHarness.Conflict();

    Assert.Null(await h.Orders.FailIfTimedOutAsync(order.Id, Cutoff));
  }

  [Fact]
  public async Task IdleOrderIds_AreReadWithTheGivenCutoff()
  {
    var ids = new[] { Guid.NewGuid(), Guid.NewGuid() };
    h.OrderRepo.Setup(r => r.GetIdsOfActiveOrdersIdleSinceAsync(Cutoff, It.IsAny<CancellationToken>()))
      .ReturnsAsync(ids);

    Assert.Equal(ids, await h.Orders.GetIdleOrderIdsAsync(Cutoff));
  }

  // ---------- stored step results ----------

  [Fact]
  public async Task StepResult_IsReadFromTheCompletedStep()
  {
    var order = Given(OrderStatus.InProgress, [Completed, InProgress, Received]);
    order.Step(OrderStepCatalog.Apim).Result = TestOrders.ApimResultJson(ApimEnvironmentName.SB, ApimEnvironmentName.QA);

    var result = await h.Orders.GetStepResultAsync<ApimStepResult>(order.Id, OrderStepCatalog.Apim);

    Assert.Equal([ApimEnvironmentName.SB, ApimEnvironmentName.QA], result.Results.Select(r => r.Environment));
    Assert.All(result.Results, r => Assert.Equal(TestOrders.SubscriptionName, r.ApimSubscriptionName));
  }

  [Fact]
  public async Task StepResult_OfAStepThatIsNotCompleted_IsAnError()
  {
    var order = Given(OrderStatus.InProgress, [InProgress, Received, Received]);
    order.Step(OrderStepCatalog.Apim).Result = TestOrders.ApimResultJson(ApimEnvironmentName.SB);

    await Assert.ThrowsAsync<InvalidOperationException>(() =>
      h.Orders.GetStepResultAsync<ApimStepResult>(order.Id, OrderStepCatalog.Apim));
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  public async Task StepResult_Missing_IsAnError(string? stored)
  {
    var order = Given(OrderStatus.InProgress, [Completed, InProgress, Received]);
    order.Step(OrderStepCatalog.Apim).Result = stored;

    await Assert.ThrowsAsync<InvalidOperationException>(() =>
      h.Orders.GetStepResultAsync<ApimStepResult>(order.Id, OrderStepCatalog.Apim));
  }

  [Fact]
  public async Task StepResult_UnknownOrderOrStep_IsNotFound()
  {
    var order = Given(OrderStatus.InProgress, [Completed, InProgress, Received]);

    await Assert.ThrowsAsync<NotFoundException>(() =>
      h.Orders.GetStepResultAsync<ApimStepResult>(Guid.NewGuid(), OrderStepCatalog.Apim));
    await Assert.ThrowsAsync<NotFoundException>(() =>
      h.Orders.GetStepResultAsync<ApimStepResult>(order.Id, "unknown-service"));
  }
}
