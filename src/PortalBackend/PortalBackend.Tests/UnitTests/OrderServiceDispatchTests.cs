using Entities;
using Entities.Enums;
using Messaging;
using Messaging.Dtos;
using Messaging.Dtos.ServiceBusMessages;
using Moq;
using PortalBackend.Tests.TestData;
using Services;
using static Entities.Enums.StepStatus;

namespace PortalBackend.Tests.UnitTests;

/// <summary>Sending the first command again for an order that was saved but never started.</summary>
public class OrderServiceDispatchTests
{
  private readonly OrderServiceHarness h = new();

  private Order Given(OrderStatus status, StepStatus[] steps, string environments = "sandbox")
  {
    var order = TestOrders.ThreePl(status, steps);
    order.Answers.Add(new OrderAnswer
    {
      QuestionId = QuestionIds.ThreePlEnvironments, QuestionText = "Environments?", Value = environments
    });
    h.HasOrder(order);
    return order;
  }

  private Order Undispatched(string environments = "sandbox") =>
    Given(OrderStatus.Received, [Received, Received, Received], environments);

  [Fact]
  public async Task UndispatchedOrder_SendsCreateSubscriptionBuiltFromTheStoredOrder()
  {
    var order = Undispatched();

    var sent = await h.Orders.DispatchFirstStepAsync(order.Id);

    Assert.True(sent);
    var published = Assert.Single(h.Publisher.Published);
    Assert.Equal(ServiceBusPublisher.EventTypes.CreateSubscription, published.EventType);
    Assert.Equal($"{order.Id}-CreateSubscription", published.MessageId);
    var message = Assert.IsType<CreateSubscriptionMessage>(published.Payload);
    Assert.Equal(new CreateSubscriptionMessage(order.Id, TestFlows.TypeName, order.PartnerName,
      message.Environments, order.RequestedBy, order.CreatedAt), message);
    Assert.Equal([ApimEnvironmentName.SB], message.Environments);
  }

  [Fact]
  public async Task UndispatchedOrder_IsMarkedAsStarted()
  {
    var order = Undispatched();

    await h.Orders.DispatchFirstStepAsync(order.Id);

    Assert.Equal(OrderStatus.InProgress, order.Status);
    Assert.Equal([InProgress, Received, Received], order.Steps.OrderBy(s => s.StepOrder).Select(s => s.Status));
    Assert.Equal(1, h.Saves);
  }

  [Theory]
  [InlineData("sandbox, qa", new[] { ApimEnvironmentName.SB, ApimEnvironmentName.QA })]
  [InlineData("dev,prod", new[] { ApimEnvironmentName.DEV, ApimEnvironmentName.PROD })]
  [InlineData("sandbox, sandbox", new[] { ApimEnvironmentName.SB })]
  public async Task Environments_AreReadFromTheStoredAnswer(string stored, ApimEnvironmentName[] expected)
  {
    var order = Undispatched(stored);

    await h.Orders.DispatchFirstStepAsync(order.Id);

    Assert.Equal(expected, h.Publisher.Single<CreateSubscriptionMessage>(
      ServiceBusPublisher.EventTypes.CreateSubscription).Environments);
  }

  [Fact]
  public async Task OrderWithoutEnvironmentsAnswer_IsAnError()
  {
    var order = TestOrders.ThreePl(OrderStatus.Received, [Received, Received, Received]);
    h.HasOrder(order);

    await Assert.ThrowsAsync<InvalidOperationException>(() => h.Orders.DispatchFirstStepAsync(order.Id));
    Assert.Empty(h.Publisher.Published);
  }

  [Theory]
  [InlineData(OrderStatus.InProgress, InProgress)]
  [InlineData(OrderStatus.Failed, Failed)]
  [InlineData(OrderStatus.Completed, Completed)]
  public async Task OrderThatHasStartedOrEnded_IsLeftAlone(OrderStatus status, StepStatus firstStep)
  {
    var order = Given(status, [firstStep, Received, Received]);

    Assert.False(await h.Orders.DispatchFirstStepAsync(order.Id));
    Assert.Empty(h.Publisher.Published);
    Assert.Equal(0, h.Saves);
  }

  [Fact]
  public async Task UnknownOrder_IsLeftAlone()
  {
    Assert.False(await h.Orders.DispatchFirstStepAsync(Guid.NewGuid()));
    Assert.Empty(h.Publisher.Published);
  }

  [Fact]
  public async Task PublishFailure_IsThrownAndTheOrderStaysUnstarted()
  {
    var order = Undispatched();
    h.Publisher.FailWhen = _ => new InvalidOperationException("Service Bus is down");

    await Assert.ThrowsAsync<InvalidOperationException>(() => h.Orders.DispatchFirstStepAsync(order.Id));

    Assert.Equal(OrderStatus.Received, order.Status);
    Assert.Equal(0, h.Saves);
  }

  [Fact]
  public async Task UndispatchedOrderIds_AreReadWithTheGivenTime()
  {
    var createdBefore = DateTimeOffset.UtcNow.AddMinutes(-1);
    var ids = new[] { Guid.NewGuid() };
    h.OrderRepo.Setup(r => r.GetIdsOfUndispatchedOrdersAsync(createdBefore, It.IsAny<CancellationToken>()))
      .ReturnsAsync(ids);

    Assert.Equal(ids, await h.Orders.GetUndispatchedOrderIdsAsync(createdBefore));
  }
}
