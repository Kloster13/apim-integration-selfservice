using System.Text.Json;
using Contracts.RepositoryContracts;
using Entities;
using Entities.Enums;
using Messaging;
using Messaging.Dtos;
using Messaging.Dtos.ServiceBusMessages;
using Microsoft.Extensions.DependencyInjection;
using PortalBackend.Tests.IntegrationTests.Infrastructure;
using PortalBackend.Tests.TestData;
using PortalWebApi.BackgroundServices;
using Services;
using Services.Dtos;
using static Entities.Enums.StepStatus;

namespace PortalBackend.Tests.IntegrationTests;

/// <summary>
/// The real order flow on the database: the services, the handler and its strategies, with only Service Bus replaced
/// by a spy. Every call runs in its own scope, as each request and each message does in the portal.
/// </summary>
[Collection(DatabaseCollection.Name)]
[Trait("Category", "Integration")]
public class OrderFlowDatabaseTests(DatabaseFixture db) : DatabaseTest(db)
{
  private async Task<T> InScope<T>(Func<IServiceProvider, Task<T>> work)
  {
    await using var scope = Scope();
    return await work(scope.ServiceProvider);
  }

  private async Task InScope(Func<IServiceProvider, Task> work)
  {
    await using var scope = Scope();
    await work(scope.ServiceProvider);
  }

  private async Task<Guid> CreateOrderAsync(bool pushWithOAuth = false)
  {
    var answers = await ThreePlAnswersAsync(pushWithOAuth);
    var confirmation = await InScope(sp => sp.GetRequiredService<OrderService>()
      .CreateOrderAsync(new CreateOrderRequest(IntegrationTypeIds.ThreePl, TestOrders.RequestedBy, answers)));
    return confirmation.OrderId;
  }

  private async Task<Order> ReadOrderAsync(Guid orderId) =>
    (await InScope(sp => sp.GetRequiredService<IOrderRepository>().GetTrackedWithStepsAsync(orderId)))!;

  private Task HandleAsync(OrderStepUpdated message) =>
    InScope(sp => sp.GetRequiredService<OrderUpdatedHandler>().HandleAsync(message, CancellationToken.None));

  private static OrderStepUpdated Done(Guid orderId, string serviceName, string? resultJson = null) =>
    new(orderId, TestOrders.RequestedBy, serviceName, true,
      Result: resultJson is null ? null : JsonDocument.Parse(resultJson).RootElement);

  // ---------- placing an order ----------

  [Fact]
  public async Task CreateOrder_SavesTheOrderAndStartsTheFirstStep()
  {
    var orderId = await CreateOrderAsync();

    var order = await ReadOrderAsync(orderId);
    Assert.Equal(OrderStatus.InProgress, order.Status);
    Assert.Equal("Acme Logistics", order.PartnerName);
    Assert.Equal([InProgress, Received, Received], order.Steps.OrderBy(s => s.StepOrder).Select(s => s.Status));
    Assert.Equal(5, await Db.CountAsync("order_answer", $"order_id = '{orderId}'"));

    var message = Publisher.Single<CreateSubscriptionMessage>(ServiceBusPublisher.EventTypes.CreateSubscription);
    Assert.Equal(orderId, message.OrderId);
    Assert.Equal([ApimEnvironmentName.SB], message.Environments);
    // Postgres keeps microseconds and the message keeps ticks, so the two may differ by less than a microsecond.
    Assert.True((message.OrderCreatedAt - order.CreatedAt).Duration() < TimeSpan.FromMilliseconds(1));
  }

  [Fact]
  public async Task CreateOrder_StoresTheAnswersAsTheyWereGiven()
  {
    var orderId = await CreateOrderAsync(pushWithOAuth: true);

    var order = await InScope(sp => sp.GetRequiredService<IOrderRepository>().GetWithAnswersAsync(orderId));

    Assert.Contains(order!.Answers, a => a.QuestionId == QuestionIds.ThreePlEnvironments && a.Value == "sandbox");
    Assert.Contains(order.Answers, a => a.QuestionId == QuestionIds.ThreePlClientId && a.Value == "client-123");
    Assert.All(order.Answers, a => Assert.False(string.IsNullOrWhiteSpace(a.QuestionText)));
  }

  [Fact]
  public async Task CreateOrder_RejectedFlow_SavesNothing()
  {
    var answers = (await ThreePlAnswersAsync()).Take(2).ToList();

    await Assert.ThrowsAsync<FlowValidationException>(() => InScope(sp => sp.GetRequiredService<OrderService>()
      .CreateOrderAsync(new CreateOrderRequest(IntegrationTypeIds.ThreePl, TestOrders.RequestedBy, answers))));

    Assert.Equal(0, await Db.CountAsync("orders"));
    Assert.Empty(Publisher.Published);
  }

  // ---------- the whole flow ----------

  [Fact]
  public async Task AllStepsSucceed_TheOrderIsCompletedWithResults()
  {
    var orderId = await CreateOrderAsync(pushWithOAuth: true);

    await HandleAsync(Done(orderId, OrderStepCatalog.Apim, TestOrders.ApimResultJson(ApimEnvironmentName.SB)));
    await HandleAsync(Done(orderId, OrderStepCatalog.EntraId, """{"result":"simulated"}"""));
    await HandleAsync(Done(orderId, OrderStepCatalog.KeyVault, TestOrders.KeyVaultResultJson(ApimEnvironmentName.SB)));

    Assert.Equal(
    [
      ServiceBusPublisher.EventTypes.CreateSubscription,
      ServiceBusPublisher.EventTypes.CreateEntraIdAccess,
      ServiceBusPublisher.EventTypes.RegisterPartnerTags,
      ServiceBusPublisher.EventTypes.OrderCompleted
    ], Publisher.Published.Select(p => p.EventType));

    var status = Assert.Single(await InScope(sp =>
      sp.GetRequiredService<OrderService>().GetOrderStatusAsync(TestOrders.RequestedBy)));
    Assert.Equal("Completed", status.Status);
    Assert.All(status.Steps, s => Assert.Equal("Completed", s.Status));
    var sandbox = Assert.Single(status.Results);
    Assert.Equal("Sandbox", sandbox.Environment);
    Assert.Contains(sandbox.Items, i => i.Label == "Subscription" && i.Value == TestOrders.SubscriptionName);
    Assert.Contains(sandbox.Items, i => i.Label == "PartnerID" && i.Value == TestOrders.PartnerId);
  }

  [Fact]
  public async Task KeyVaultCommand_IsBuiltFromTheStoredApimResultAndAnswers()
  {
    var orderId = await CreateOrderAsync(pushWithOAuth: true);
    await HandleAsync(Done(orderId, OrderStepCatalog.Apim, TestOrders.ApimResultJson(ApimEnvironmentName.SB)));

    await HandleAsync(Done(orderId, OrderStepCatalog.EntraId));

    var message = Assert.IsType<RegisterPartnerTagsMessage>(Publisher.Published[^1].Payload);
    var order = await ReadOrderAsync(orderId);
    Assert.Equal([ApimEnvironmentName.SB], message.Environments);
    Assert.Equal(TestOrders.SubscriptionName, message.ApimSubscriptionName);
    Assert.Equal(TestOrders.PartnerId, message.PartnerId);
    Assert.Contains(new KeyValuePair<string, string>("ClientID", "client-123"), message.Tags);
    Assert.Contains(new KeyValuePair<string, string>("SecurityModelOauth", "Y"), message.Tags);
    Assert.Equal(order.CreatedAt, message.OrderCreatedAt);
  }

  [Fact]
  public async Task StepFails_TheOrderFailsAndTheTextIsShown()
  {
    var orderId = await CreateOrderAsync();

    await HandleAsync(new OrderStepUpdated(orderId, TestOrders.RequestedBy, OrderStepCatalog.Apim, false,
      ErrorCode: StepErrorCodes.AlreadyExists, UserMessage: StepErrorMessages.AlreadyExists));

    var failed = Assert.IsType<OrderFailedMessage>(Publisher.Published[^1].Payload);
    Assert.Equal(StepErrorCodes.AlreadyExists, failed.ErrorCode);

    var status = Assert.Single(await InScope(sp =>
      sp.GetRequiredService<OrderService>().GetOrderStatusAsync(TestOrders.RequestedBy)));
    Assert.Equal("Failed", status.Status);
    // The steps come in database order; the frontend sorts them by StepOrder.
    Assert.Equal(StepErrorMessages.AlreadyExists,
      status.Steps.Single(s => s.ServiceName == OrderStepCatalog.Apim).ErrorUserMessage);
    Assert.Empty(status.Results);
  }

  [Fact]
  public async Task RedeliveredUpdate_DoesNotChangeTheOrderAgain()
  {
    var orderId = await CreateOrderAsync();
    var update = Done(orderId, OrderStepCatalog.Apim, TestOrders.ApimResultJson(ApimEnvironmentName.SB));
    await HandleAsync(update);
    var before = await ReadOrderAsync(orderId);

    await HandleAsync(update);

    var after = await ReadOrderAsync(orderId);
    Assert.Equal(before.Steps.OrderBy(s => s.StepOrder).Select(s => (s.Status, s.UpdatedAt)),
      after.Steps.OrderBy(s => s.StepOrder).Select(s => (s.Status, s.UpdatedAt)));
    Assert.Equal(2, Publisher.Published.Count(p => p.EventType == ServiceBusPublisher.EventTypes.CreateEntraIdAccess));
  }

  // ---------- timeout ----------

  private Task MakeIdleAsync(Guid orderId) =>
    Db.ExecuteAsync($"UPDATE {Db.Table("order_step")} SET updated_at = now() - interval '1 hour' WHERE order_id = '{orderId}'");

  [Fact]
  public async Task StuckOrder_IsFoundAndFailedByTheTimeout()
  {
    var orderId = await CreateOrderAsync();
    await MakeIdleAsync(orderId);
    var cutoff = DateTimeOffset.UtcNow.AddMinutes(-15);

    var idle = await InScope(sp => sp.GetRequiredService<OrderService>().GetIdleOrderIdsAsync(cutoff));
    var failed = await InScope(sp => sp.GetRequiredService<OrderService>().FailIfTimedOutAsync(orderId, cutoff));

    Assert.Equal([orderId], idle);
    Assert.Equal(StepErrorCodes.Timeout, failed?.ErrorCode);
    var order = await ReadOrderAsync(orderId);
    Assert.Equal(OrderStatus.Failed, order.Status);
    Assert.Equal(StepErrorCodes.Timeout, order.Steps.Single(s => s.StepOrder == 1).ErrorCode);
    Assert.Empty(await InScope(sp => sp.GetRequiredService<OrderService>().GetIdleOrderIdsAsync(cutoff)));
  }

  [Fact]
  public async Task WorkerAnswersWhileTheTimeoutRuns_TheWorkerWins()
  {
    var orderId = await CreateOrderAsync();
    await MakeIdleAsync(orderId);
    var cutoff = DateTimeOffset.UtcNow.AddMinutes(-15);

    // The watchdog has read the order (it is tracked in its scope) when the worker's answer is saved.
    await using var watchdog = Scope();
    await watchdog.ServiceProvider.GetRequiredService<IOrderRepository>().GetTrackedWithStepsAsync(orderId);
    await HandleAsync(Done(orderId, OrderStepCatalog.Apim, TestOrders.ApimResultJson(ApimEnvironmentName.SB)));

    var failed = await watchdog.ServiceProvider.GetRequiredService<OrderService>().FailIfTimedOutAsync(orderId, cutoff);

    Assert.Null(failed);
    var order = await ReadOrderAsync(orderId);
    Assert.Equal(OrderStatus.InProgress, order.Status);
    Assert.Equal([Completed, InProgress, Received], order.Steps.OrderBy(s => s.StepOrder).Select(s => s.Status));
  }

  [Fact]
  public async Task WorkerAnswersAfterTheTimeout_IsIgnored()
  {
    var orderId = await CreateOrderAsync();
    await MakeIdleAsync(orderId);
    await InScope(sp => sp.GetRequiredService<OrderService>()
      .FailIfTimedOutAsync(orderId, DateTimeOffset.UtcNow.AddMinutes(-15)));
    var publishedBefore = Publisher.Published.Count;

    await HandleAsync(Done(orderId, OrderStepCatalog.Apim));

    Assert.Equal(publishedBefore, Publisher.Published.Count);
    Assert.Equal(OrderStatus.Failed, (await ReadOrderAsync(orderId)).Status);
  }

  // ---------- Service Bus down when the order is placed ----------

  [Fact]
  public async Task ServiceBusDown_TheOrderIsSavedAndSentLaterByTheRetry()
  {
    Publisher.FailWhen = _ => new InvalidOperationException("Service Bus is down");

    var orderId = await CreateOrderAsync();

    var saved = await ReadOrderAsync(orderId);
    Assert.Equal(OrderStatus.Received, saved.Status);
    Assert.All(saved.Steps, s => Assert.Equal(Received, s.Status));

    // The retry only takes orders older than its delay. Here the delay is pretended away by asking with a later time.
    Publisher.FailWhen = _ => null;
    var later = DateTimeOffset.UtcNow.AddMinutes(1);
    var undispatched = await InScope(sp => sp.GetRequiredService<OrderService>().GetUndispatchedOrderIdsAsync(later));
    var sent = await InScope(sp => sp.GetRequiredService<OrderService>().DispatchFirstStepAsync(orderId));

    Assert.Equal([orderId], undispatched);
    Assert.True(sent);
    var order = await ReadOrderAsync(orderId);
    Assert.Equal(OrderStatus.InProgress, order.Status);
    Assert.Equal([InProgress, Received, Received], order.Steps.OrderBy(s => s.StepOrder).Select(s => s.Status));
    var message = Publisher.Single<CreateSubscriptionMessage>(ServiceBusPublisher.EventTypes.CreateSubscription);
    Assert.Equal(orderId, message.OrderId);
    Assert.Equal([ApimEnvironmentName.SB], message.Environments);
    Assert.Empty(await InScope(sp => sp.GetRequiredService<OrderService>().GetUndispatchedOrderIdsAsync(later)));
  }

  [Fact]
  public async Task DispatchedOrder_IsNotSentAgain()
  {
    var orderId = await CreateOrderAsync();

    var sent = await InScope(sp => sp.GetRequiredService<OrderService>().DispatchFirstStepAsync(orderId));

    Assert.False(sent);
    Assert.Single(Publisher.Published);
  }
}
