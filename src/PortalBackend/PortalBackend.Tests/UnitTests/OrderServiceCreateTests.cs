using Entities;
using Entities.Enums;
using Messaging;
using Messaging.Dtos;
using Messaging.Dtos.ServiceBusMessages;
using Moq;
using PortalBackend.Tests.TestData;
using Services;
using Services.Dtos;

namespace PortalBackend.Tests.UnitTests;

public class OrderServiceCreateTests
{
  private readonly OrderServiceHarness h = new();
  private Order? created;

  public OrderServiceCreateTests()
  {
    UseType(TestFlows.ThreePl());
    h.OrderRepo.Setup(r => r.CreateOrderAsync(It.IsAny<Order>(), It.IsAny<CancellationToken>()))
      .Callback((Order order, CancellationToken _) =>
      {
        order.Id = Guid.NewGuid(); // the database assigns the id
        created = order;
      })
      .ReturnsAsync((Order order, CancellationToken _) => order);
    h.OrderRepo.Setup(r => r.GetTrackedWithStepsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
      .ReturnsAsync(() => created);
  }

  private void UseType(IntegrationType type) =>
    h.IntegrationRepo.Setup(r => r.GetByIdWithQuestionsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
      .ReturnsAsync(type);

  private static CreateOrderRequest Request(List<QuestionAnswerDto>? answers = null,
    string requestedBy = TestOrders.RequestedBy) =>
    new(IntegrationTypeIds.ThreePl, requestedBy, answers ?? TestFlows.CompleteAnswers());

  // ---------- happy path ----------

  [Fact]
  public async Task CreatesTheOrderWithThreeStepsInOrder()
  {
    var before = DateTimeOffset.UtcNow;

    var confirmation = await h.Orders.CreateOrderAsync(Request());

    Assert.NotNull(created);
    Assert.Equal(created.Id, confirmation.OrderId);
    Assert.Equal(IntegrationTypeIds.ThreePl, created.IntegrationTypeId);
    Assert.Equal(TestOrders.RequestedBy, created.RequestedBy);
    Assert.Equal("Acme Logistics", created.PartnerName);
    Assert.InRange(created.CreatedAt, before, DateTimeOffset.UtcNow);
    Assert.Equal(4, created.Answers.Count);
    Assert.Equal([OrderStepCatalog.Apim, OrderStepCatalog.EntraId, OrderStepCatalog.KeyVault],
      created.Steps.OrderBy(s => s.StepOrder).Select(s => s.ServiceName));
    Assert.Equal([1, 2, 3], created.Steps.Select(s => s.StepOrder).Order());
  }

  [Fact]
  public async Task PublishesCreateSubscriptionWithTheChosenEnvironments()
  {
    await h.Orders.CreateOrderAsync(Request(TestFlows.CompleteAnswers(
      environments: [TestFlows.EnvSandbox, TestFlows.EnvQa])));

    var published = Assert.Single(h.Publisher.Published);
    Assert.Equal(ServiceBusPublisher.EventTypes.CreateSubscription, published.EventType);
    Assert.Equal($"{created!.Id}-CreateSubscription", published.MessageId);

    var message = Assert.IsType<CreateSubscriptionMessage>(published.Payload);
    Assert.Equal(created.Id, message.OrderId);
    Assert.Equal(TestFlows.TypeName, message.IntegrationName);
    Assert.Equal("Acme Logistics", message.PartnerName);
    Assert.Equal([ApimEnvironmentName.SB, ApimEnvironmentName.QA], message.Environments);
    Assert.Equal(TestOrders.RequestedBy, message.RequestedBy);
    Assert.Equal(created.CreatedAt, message.OrderCreatedAt);
  }

  [Fact]
  public async Task AfterPublishing_FirstStepAndOrderAreInProgress()
  {
    await h.Orders.CreateOrderAsync(Request());

    Assert.Equal(OrderStatus.InProgress, created!.Status);
    Assert.Equal([StepStatus.InProgress, StepStatus.Received, StepStatus.Received],
      created.Steps.OrderBy(s => s.StepOrder).Select(s => s.Status));
    Assert.Equal(2, h.Saves); // the order, then the in-progress mark
  }

  [Fact]
  public async Task OrderIsSavedBeforeTheCommandIsPublished()
  {
    var savesWhenPublished = -1;
    h.Publisher.OnPublished = _ => savesWhenPublished = h.Saves;

    await h.Orders.CreateOrderAsync(Request());

    Assert.Equal(1, savesWhenPublished);
  }

  [Fact]
  public async Task ConflictWhenMarkingTheFirstStep_IsIgnored()
  {
    // A fast worker answered first, and its answer is newer than the mark.
    h.FailSave = save => save == 2 ? OrderServiceHarness.Conflict() : null;

    var confirmation = await h.Orders.CreateOrderAsync(Request());

    Assert.Equal(created!.Id, confirmation.OrderId);
    Assert.Single(h.Publisher.Published);
  }

  [Fact]
  public async Task PublishFailure_StillReturnsTheSavedOrder()
  {
    // The partner must not see an error for an order that exists. The dispatch retry starts it later.
    h.Publisher.FailWhen = _ => new InvalidOperationException("Service Bus is down");

    var confirmation = await h.Orders.CreateOrderAsync(Request());

    Assert.Equal(created!.Id, confirmation.OrderId);
    Assert.Equal(1, h.Saves);
    Assert.Equal(OrderStatus.Received, created.Status);
    Assert.All(created.Steps, s => Assert.Equal(StepStatus.Received, s.Status));
  }

  [Fact]
  public async Task FailureWhenMarkingTheFirstStep_StillReturnsTheSavedOrder()
  {
    // The command went out, but the mark was not saved. The order looks unstarted and is sent again, which is safe.
    h.FailSave = save => save == 2 ? new TimeoutException("Database unavailable") : null;

    var confirmation = await h.Orders.CreateOrderAsync(Request());

    Assert.Equal(created!.Id, confirmation.OrderId);
    Assert.Single(h.Publisher.Published);
  }

  [Fact]
  public async Task CancellationWhilePublishing_IsThrown()
  {
    h.Publisher.FailWhen = _ => new OperationCanceledException();

    await Assert.ThrowsAnyAsync<OperationCanceledException>(() => h.Orders.CreateOrderAsync(Request()));

    Assert.Equal(1, h.Saves);
  }

  [Fact]
  public async Task SaveFailure_IsThrownAndNothingIsPublished()
  {
    h.FailSave = _ => new TimeoutException("Database unavailable");

    await Assert.ThrowsAsync<TimeoutException>(() => h.Orders.CreateOrderAsync(Request()));

    Assert.Empty(h.Publisher.Published);
  }

  // ---------- rejected orders ----------

  [Theory]
  [InlineData("")]
  [InlineData("   ")]
  public async Task MissingRequestedBy_IsRejected(string requestedBy)
  {
    await Assert.ThrowsAsync<ArgumentException>(() => h.Orders.CreateOrderAsync(Request(requestedBy: requestedBy)));

    AssertNothingHappened();
  }

  [Fact]
  public async Task TypeThatCannotBeOrdered_IsRejected()
  {
    UseType(TestFlows.ThreePl(id: Guid.NewGuid()));

    await Assert.ThrowsAsync<NotSupportedException>(() => h.Orders.CreateOrderAsync(Request()));

    AssertNothingHappened();
  }

  [Fact]
  public async Task IncompleteFlow_IsRejected()
  {
    var answers = TestFlows.CompleteAnswers().Take(2).ToList();

    var error = await Assert.ThrowsAsync<FlowValidationException>(() => h.Orders.CreateOrderAsync(Request(answers)));

    Assert.Equal(QuestionIds.ThreePlEnvironments, error.QuestionId);
    AssertNothingHappened();
  }

  [Fact]
  public async Task TooLongPartnerName_IsRejected()
  {
    var answers = TestFlows.CompleteAnswers(partnerName: new string('a', 201));

    await Assert.ThrowsAsync<FlowValidationException>(() => h.Orders.CreateOrderAsync(Request(answers)));

    AssertNothingHappened();
  }

  private void AssertNothingHappened()
  {
    Assert.Null(created);
    Assert.Equal(0, h.Saves);
    Assert.Empty(h.Publisher.Published);
  }
}
