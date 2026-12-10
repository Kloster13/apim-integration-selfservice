using System.Text.Json;
using Entities;
using Entities.Enums;
using Messaging;
using Messaging.Dtos;
using Messaging.Dtos.ServiceBusMessages;
using Microsoft.Extensions.Logging.Abstractions;
using PortalBackend.Tests.TestData;
using PortalWebApi.BackgroundServices;
using Services;
using static Entities.Enums.StepStatus;

namespace PortalBackend.Tests.UnitTests;

public class OrderUpdatedHandlerTests
{
  private readonly OrderServiceHarness h = new();

  private OrderUpdatedHandler CreateHandler() =>
    new(h.Publisher.Object, h.Orders, h.Flow, NullLogger<OrderUpdatedHandler>.Instance);

  private Order Given(OrderStatus status, params StepStatus[] steps)
  {
    var order = TestOrders.ThreePl(status, steps);
    h.HasOrder(order);
    return order;
  }

  private static OrderStepUpdated Update(Order order, string serviceName, bool succeeded = true,
    string? errorCode = null, string? userMessage = null) =>
    new(order.Id, order.RequestedBy, serviceName, succeeded, ErrorCode: errorCode, UserMessage: userMessage);

  private Task Handle(OrderStepUpdated message) => CreateHandler().HandleAsync(message, CancellationToken.None);

  // ---------- next step ----------

  [Fact]
  public async Task ApimDone_StartsEntraId()
  {
    var order = Given(OrderStatus.InProgress, InProgress, Received, Received);

    await Handle(Update(order, OrderStepCatalog.Apim));

    var message = h.Publisher.Single<CreateEntraIdAccess>(ServiceBusPublisher.EventTypes.CreateEntraIdAccess);
    Assert.Equal(order.Id, message.OrderId);
    Assert.Equal(TestFlows.TypeName, message.IntegrationName);
    Assert.Equal(TestOrders.RequestedBy, message.RequestedBy);
    Assert.Equal($"{order.Id}-CreateEntraIdAccess", h.Publisher.Published[0].MessageId);
  }

  [Fact]
  public async Task EntraIdDone_StartsKeyVaultWithWhatTheEarlierStepsAndAnswersGave()
  {
    var order = Given(OrderStatus.InProgress, Completed, InProgress, Received);
    order.Step(OrderStepCatalog.Apim).Result = TestOrders.ApimResultJson(ApimEnvironmentName.SB, ApimEnvironmentName.QA);

    await Handle(Update(order, OrderStepCatalog.EntraId));

    var message = h.Publisher.Single<RegisterPartnerTagsMessage>(ServiceBusPublisher.EventTypes.RegisterPartnerTags);
    Assert.Equal(order.Id, message.OrderId);
    Assert.Equal(TestOrders.RequestedBy, message.RequestedBy);
    Assert.Equal([ApimEnvironmentName.SB, ApimEnvironmentName.QA], message.Environments);
    Assert.Equal(TestOrders.SubscriptionName, message.ApimSubscriptionName);
    Assert.Equal(TestOrders.PartnerId, message.PartnerId);
    Assert.Contains(new KeyValuePair<string, string>("PartnerID", TestOrders.PartnerId), message.Tags);
    Assert.Equal(TestOrders.CreatedAt, message.OrderCreatedAt);
    Assert.Equal($"{order.Id}-RegisterPartnerTags", h.Publisher.Published[0].MessageId);
  }

  [Fact]
  public async Task EntraIdDone_ButApimGaveNoSubscriptions_IsAnError()
  {
    var order = Given(OrderStatus.InProgress, Completed, InProgress, Received);
    order.Step(OrderStepCatalog.Apim).Result = """{"results":[]}""";

    await Assert.ThrowsAsync<InvalidOperationException>(() => Handle(Update(order, OrderStepCatalog.EntraId)));

    Assert.Empty(h.Publisher.Published);
  }

  [Fact]
  public async Task RedeliveredUpdate_PublishesTheNextCommandAgainWithTheSameMessageId()
  {
    var order = Given(OrderStatus.InProgress, InProgress, Received, Received);
    await Handle(Update(order, OrderStepCatalog.Apim));

    await Handle(Update(order, OrderStepCatalog.Apim));

    Assert.Equal(2, h.Publisher.Published.Count);
    Assert.Single(h.Publisher.Published.Select(p => p.MessageId).Distinct());
    Assert.Equal(1, h.Saves);
  }

  // ---------- end of the order ----------

  [Fact]
  public async Task LastStepDone_PublishesOrderCompleted()
  {
    var order = Given(OrderStatus.InProgress, Completed, Completed, InProgress);

    await Handle(Update(order, OrderStepCatalog.KeyVault));

    var message = h.Publisher.Single<OrderCompletedMessage>(ServiceBusPublisher.EventTypes.OrderCompleted);
    Assert.Equal(new OrderCompletedMessage(order.Id, TestOrders.RequestedBy, TestFlows.TypeName), message);
    Assert.Equal($"{order.Id}-OrderCompleted", h.Publisher.Published[0].MessageId);
  }

  [Fact]
  public async Task StepFailed_PublishesOrderFailedWithCodeAndText()
  {
    var order = Given(OrderStatus.InProgress, Completed, InProgress, Received);

    await Handle(Update(order, OrderStepCatalog.EntraId, succeeded: false,
      errorCode: StepErrorCodes.ConfigMissing, userMessage: "Shown to partner"));

    var message = h.Publisher.Single<OrderFailedMessage>(ServiceBusPublisher.EventTypes.OrderFailed);
    Assert.Equal(new OrderFailedMessage(order.Id, TestOrders.RequestedBy, OrderStepCatalog.EntraId,
      StepErrorCodes.ConfigMissing, "Shown to partner"), message);
    Assert.Equal($"{order.Id}-OrderFailed", h.Publisher.Published[0].MessageId);
  }

  [Fact]
  public async Task StepFailedWithoutCode_UsesTheGenericCodeAndText()
  {
    var order = Given(OrderStatus.InProgress, InProgress, Received, Received);

    await Handle(Update(order, OrderStepCatalog.Apim, succeeded: false));

    var message = h.Publisher.Single<OrderFailedMessage>(ServiceBusPublisher.EventTypes.OrderFailed);
    Assert.Equal(StepErrorCodes.Unexpected, message.ErrorCode);
    Assert.Equal(StepErrorMessages.Unexpected, message.UserMessage);
  }

  [Fact]
  public async Task IgnoredUpdate_PublishesNothing()
  {
    var order = Given(OrderStatus.Failed, Failed, Received, Received);

    await Handle(Update(order, OrderStepCatalog.Apim));

    Assert.Empty(h.Publisher.Published);
  }

  [Fact]
  public async Task PublishFailure_IsThrownSoTheUpdateIsDeliveredAgain()
  {
    var order = Given(OrderStatus.InProgress, InProgress, Received, Received);
    h.Publisher.FailWhen = _ => new InvalidOperationException("Service Bus is down");

    await Assert.ThrowsAsync<InvalidOperationException>(() => Handle(Update(order, OrderStepCatalog.Apim)));
  }
}
