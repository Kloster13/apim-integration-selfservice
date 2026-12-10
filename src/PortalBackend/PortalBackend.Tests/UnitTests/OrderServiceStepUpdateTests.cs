using System.Text.Json;
using Contracts.Exceptions;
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

public class OrderServiceStepUpdateTests
{
  private readonly OrderServiceHarness h = new();

  private Order Given(OrderStatus status, params StepStatus[] steps)
  {
    var order = TestOrders.ThreePl(status, steps);
    h.HasOrder(order);
    return order;
  }

  private static OrderStepUpdated SuccessOf(Order order, string serviceName, string? resultJson = null) =>
    new(order.Id, order.RequestedBy, serviceName, Succeeded: true,
      Result: resultJson is null ? null : JsonDocument.Parse(resultJson).RootElement);

  private static OrderStepUpdated FailureOf(Order order, string serviceName, string code = StepErrorCodes.AlreadyExists) =>
    new(order.Id, order.RequestedBy, serviceName, Succeeded: false, ErrorCode: code, UserMessage: "Shown to partner");

  private Task<StepUpdateResult> Apply(OrderStepUpdated message) => h.Orders.ApplyStepUpdateAsync(message);

  // ---------- success ----------

  [Fact]
  public async Task StepSucceeded_StartsTheNextStep()
  {
    var order = Given(OrderStatus.InProgress, InProgress, Received, Received);
    var json = TestOrders.ApimResultJson(ApimEnvironmentName.SB);

    var result = await Apply(SuccessOf(order, OrderStepCatalog.Apim, json));

    Assert.Equal(StepUpdateOutcome.Advanced, result.Outcome);
    Assert.Equal(OrderStepCatalog.EntraId, result.NextServiceName);
    Assert.Equal(TestFlows.TypeName, result.IntegrationName);
    Assert.Equal(Completed, order.Step(OrderStepCatalog.Apim).Status);
    Assert.Equal(InProgress, order.Step(OrderStepCatalog.EntraId).Status);
    Assert.Equal(Received, order.Step(OrderStepCatalog.KeyVault).Status);
    Assert.Equal(OrderStatus.InProgress, order.Status);
    Assert.Equal(1, h.Saves);
  }

  [Fact]
  public async Task StepSucceeded_StoresTheResult()
  {
    var order = Given(OrderStatus.InProgress, InProgress, Received, Received);
    var json = TestOrders.ApimResultJson(ApimEnvironmentName.SB);

    await Apply(SuccessOf(order, OrderStepCatalog.Apim, json));

    var step = order.Step(OrderStepCatalog.Apim);
    Assert.Equal(JsonDocument.Parse(json).RootElement.GetRawText(), step.Result);
    Assert.Null(step.ErrorCode);
    Assert.Null(step.UserMessage);
  }

  [Fact]
  public async Task StepSucceeded_UpdatesTheTimeOfBothSteps()
  {
    var old = DateTimeOffset.UtcNow.AddHours(-1);
    var order = TestOrders.ThreePl(OrderStatus.InProgress, [InProgress, Received, Received], old);
    h.HasOrder(order);

    await Apply(SuccessOf(order, OrderStepCatalog.Apim));

    Assert.True(order.Step(OrderStepCatalog.Apim).UpdatedAt > old);
    Assert.True(order.Step(OrderStepCatalog.EntraId).UpdatedAt > old);
    Assert.Equal(old, order.Step(OrderStepCatalog.KeyVault).UpdatedAt);
  }

  [Fact]
  public async Task LastStepSucceeded_CompletesTheOrder()
  {
    var order = Given(OrderStatus.InProgress, Completed, Completed, InProgress);

    var result = await Apply(SuccessOf(order, OrderStepCatalog.KeyVault));

    Assert.Equal(StepUpdateOutcome.OrderCompleted, result.Outcome);
    Assert.Null(result.NextServiceName);
    Assert.Equal(OrderStatus.Completed, order.Status);
    Assert.Equal(1, h.Saves);
  }

  [Fact]
  public async Task AnswerBeforeTheInProgressMarkIsSaved_MovesTheOrderToInProgress()
  {
    // A fast worker answered before CreateOrderAsync marked the first step.
    var order = Given(OrderStatus.Received, Received, Received, Received);

    var result = await Apply(SuccessOf(order, OrderStepCatalog.Apim));

    Assert.Equal(StepUpdateOutcome.Advanced, result.Outcome);
    Assert.Equal(OrderStatus.InProgress, order.Status);
  }

  // ---------- failure ----------

  [Fact]
  public async Task StepFailed_FailsTheOrderAndKeepsCodeAndText()
  {
    var order = Given(OrderStatus.InProgress, InProgress, Received, Received);

    var result = await Apply(FailureOf(order, OrderStepCatalog.Apim));

    Assert.Equal(StepUpdateOutcome.OrderFailed, result.Outcome);
    Assert.Equal(StepErrorCodes.AlreadyExists, result.ErrorCode);
    Assert.Equal("Shown to partner", result.UserMessage);

    var step = order.Step(OrderStepCatalog.Apim);
    Assert.Equal(Failed, step.Status);
    Assert.Equal(StepErrorCodes.AlreadyExists, step.ErrorCode);
    Assert.Equal("Shown to partner", step.UserMessage);
    Assert.Equal(OrderStatus.Failed, order.Status);
    Assert.Equal(1, h.Saves);
  }

  [Fact]
  public async Task StepFailed_LeavesTheLaterStepsAlone()
  {
    var order = Given(OrderStatus.InProgress, InProgress, Received, Received);

    await Apply(FailureOf(order, OrderStepCatalog.Apim));

    Assert.Equal(Received, order.Step(OrderStepCatalog.EntraId).Status);
    Assert.Equal(Received, order.Step(OrderStepCatalog.KeyVault).Status);
  }

  [Fact]
  public async Task StepFailedWhileOrderIsReceived_FailsTheOrder()
  {
    var order = Given(OrderStatus.Received, Received, Received, Received);

    var result = await Apply(FailureOf(order, OrderStepCatalog.Apim));

    Assert.Equal(StepUpdateOutcome.OrderFailed, result.Outcome);
    Assert.Equal(OrderStatus.Failed, order.Status);
  }

  // ---------- redelivery ----------

  [Fact]
  public async Task SameSuccessAgain_GivesTheSameOutcomeWithoutSaving()
  {
    // The first delivery was saved, but publishing the next command failed afterwards.
    var order = Given(OrderStatus.InProgress, Completed, InProgress, Received);

    var result = await Apply(SuccessOf(order, OrderStepCatalog.Apim));

    Assert.Equal(StepUpdateOutcome.Advanced, result.Outcome);
    Assert.Equal(OrderStepCatalog.EntraId, result.NextServiceName);
    Assert.Equal(0, h.Saves);
  }

  [Fact]
  public async Task SameSuccessAgainAfterTheOrderMovedOn_IsIgnored()
  {
    var order = Given(OrderStatus.InProgress, Completed, Completed, InProgress);

    var result = await Apply(SuccessOf(order, OrderStepCatalog.Apim));

    Assert.Equal(StepUpdateOutcome.Ignored, result.Outcome);
    Assert.Equal(0, h.Saves);
  }

  [Fact]
  public async Task SameLastSuccessAgain_CompletesAgain()
  {
    var order = Given(OrderStatus.Completed, Completed, Completed, Completed);

    var result = await Apply(SuccessOf(order, OrderStepCatalog.KeyVault));

    Assert.Equal(StepUpdateOutcome.OrderCompleted, result.Outcome);
    Assert.Equal(0, h.Saves);
  }

  [Fact]
  public async Task SameFailureAgain_FailsAgainWithTheStoredCode()
  {
    var order = Given(OrderStatus.Failed, Failed, Received, Received);
    order.Step(OrderStepCatalog.Apim).ErrorCode = StepErrorCodes.AlreadyExists;
    order.Step(OrderStepCatalog.Apim).UserMessage = "Stored text";

    var result = await Apply(FailureOf(order, OrderStepCatalog.Apim));

    Assert.Equal(StepUpdateOutcome.OrderFailed, result.Outcome);
    Assert.Equal(StepErrorCodes.AlreadyExists, result.ErrorCode);
    Assert.Equal("Stored text", result.UserMessage);
    Assert.Equal(0, h.Saves);
  }

  [Fact]
  public async Task LateFailureAfterTheTimeout_IsIgnored()
  {
    // The watchdog failed the step. The worker's own failure must not notify the partner a second time.
    var order = Given(OrderStatus.Failed, Failed, Received, Received);
    order.Step(OrderStepCatalog.Apim).ErrorCode = StepErrorCodes.Timeout;

    var result = await Apply(FailureOf(order, OrderStepCatalog.Apim, StepErrorCodes.AlreadyExists));

    Assert.Equal(StepUpdateOutcome.Ignored, result.Outcome);
    Assert.Equal(StepErrorCodes.Timeout, order.Step(OrderStepCatalog.Apim).ErrorCode);
    Assert.Equal(0, h.Saves);
  }

  [Fact]
  public async Task LateSuccessAfterTheTimeout_IsIgnored()
  {
    var order = Given(OrderStatus.Failed, Failed, Received, Received);

    var result = await Apply(SuccessOf(order, OrderStepCatalog.Apim));

    Assert.Equal(StepUpdateOutcome.Ignored, result.Outcome);
    Assert.Equal(Failed, order.Step(OrderStepCatalog.Apim).Status);
    Assert.Equal(OrderStatus.Failed, order.Status);
    Assert.Equal(0, h.Saves);
  }

  [Fact]
  public async Task FailureForACompletedStep_IsIgnored()
  {
    var order = Given(OrderStatus.InProgress, Completed, InProgress, Received);

    var result = await Apply(FailureOf(order, OrderStepCatalog.Apim));

    Assert.Equal(StepUpdateOutcome.Ignored, result.Outcome);
    Assert.Equal(Completed, order.Step(OrderStepCatalog.Apim).Status);
    Assert.Equal(OrderStatus.InProgress, order.Status);
    Assert.Equal(0, h.Saves);
  }

  // ---------- unknown order or step ----------

  [Fact]
  public async Task UnknownOrder_IsNotFound()
  {
    var message = new OrderStepUpdated(Guid.NewGuid(), TestOrders.RequestedBy, OrderStepCatalog.Apim, true);

    await Assert.ThrowsAsync<NotFoundException>(() => Apply(message));
  }

  [Fact]
  public async Task UnknownStep_IsNotFound()
  {
    var order = Given(OrderStatus.InProgress, InProgress, Received, Received);

    await Assert.ThrowsAsync<NotFoundException>(() => Apply(SuccessOf(order, "unknown-service")));
    Assert.Equal(0, h.Saves);
  }

  [Fact]
  public async Task ConflictOnSave_IsThrown()
  {
    var order = Given(OrderStatus.InProgress, InProgress, Received, Received);
    h.FailSave = _ => OrderServiceHarness.Conflict();

    await Assert.ThrowsAsync<ConcurrencyConflictException>(() => Apply(SuccessOf(order, OrderStepCatalog.Apim)));
  }
}
