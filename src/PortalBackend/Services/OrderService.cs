using System.Text.Json;
using Entities;
using Entities.Enums;
using Contracts.Exceptions;
using Contracts.RepositoryContracts;
using Messaging;
using Messaging.Contracts;
using Messaging.Dtos;
using Messaging.Dtos.ServiceBusMessages;
using Microsoft.Extensions.Logging;
using Services.Dtos;

namespace Services;

public enum StepUpdateOutcome
{
  /// <summary>The message did not match the current state (duplicate or out of order) and changed nothing.</summary>
  Ignored,

  /// <summary>The step succeeded and the next step is now in progress.</summary>
  Advanced,

  /// <summary>The last step succeeded and the order is completed.</summary>
  OrderCompleted,

  /// <summary>The step failed and the order is failed.</summary>
  OrderFailed
}

/// <param name="ErrorCode">Set on <see cref="StepUpdateOutcome.OrderFailed"/>: the code stored on the failed step.</param>
/// <param name="UserMessage">Set on <see cref="StepUpdateOutcome.OrderFailed"/>: the text stored on the failed step.</param>
public record StepUpdateResult(
  StepUpdateOutcome Outcome,
  string IntegrationName,
  string? NextServiceName = null,
  string? ErrorCode = null,
  string? UserMessage = null);

public class OrderService(
  IOrderRepository orderRepo,
  FlowService flowService,
  IUnitOfWork uow,
  IOrderMessagePublisher messagePublisher,
  ILogger<OrderService> logger)
{
  /// <summary>
  /// Validates the answers, saves the order with its steps and publishes the first command. If publishing fails the
  /// order stays Received.
  /// </summary>
  /// <summary>
  /// Validates the answers, saves the order with its steps and publishes the first command. If publishing fails the
  /// order stays Received.
  /// </summary>
  public async Task<OrderConfirmationResponse> CreateOrderAsync(CreateOrderRequest request,
    CancellationToken ct = default)
  {
    if (string.IsNullOrWhiteSpace(request.RequestedBy))
      throw new ArgumentException("RequestedBy is required.");

    var flow = await flowService.ValidateCompletedFlowAsync(request.IntegrationId, request.Answers, ct);
    var type = flow.Type;

    if (!IntegrationTypeIds.Orderable.Contains(type.Id))
      throw new NotSupportedException($"No integration found for: {type.Name}");

    var partnerName = flowService.GetPartnerName(flow.Answers);
    var environments = flowService.GetEnvironments(flow, request.Answers);

    var orderToCreate = new Order
    {
      IntegrationTypeId = request.IntegrationId,
      RequestedBy = request.RequestedBy,
      PartnerName = partnerName,
      CreatedAt = DateTimeOffset.UtcNow,
      Status = OrderStatus.Received,
      Answers = flow.Answers
    };
    Add3PlOrderSteps(orderToCreate);

    await orderRepo.CreateOrderAsync(orderToCreate, ct);
    await uow.SaveChangesAsync(ct);

    // An order whose first command was not sent stays Received and is retried by OrderDispatchRetryService.
    try
    {
      await PublishFirstCommandAsync(orderToCreate, type.Name, environments, ct);
      await MarkFirstStepDispatchedAsync(orderToCreate.Id, ct);
    }
    catch (Exception e) when (e is not OperationCanceledException)
    {
      logger.LogError(e, "Order {OrderId}: saved, but starting it failed. The first command is sent again later",
        orderToCreate.Id);
    }

    return new OrderConfirmationResponse(orderToCreate.Id);
  }

  /// <summary>Ids of orders older than <paramref name="createdBefore"/> whose first command was never sent.</summary>
  public Task<IReadOnlyList<Guid>> GetUndispatchedOrderIdsAsync(DateTimeOffset createdBefore,
    CancellationToken ct = default) =>
    orderRepo.GetIdsOfUndispatchedOrdersAsync(createdBefore, ct);

  /// <summary>
  /// Sends the first command again for an order that was saved but never started, built from what the order stored.
  /// </summary>
  /// <returns>True if the command was sent; false if the order has started, ended or does not exist.</returns>
  public async Task<bool> DispatchFirstStepAsync(Guid orderId, CancellationToken ct = default)
  {
    var order = await orderRepo.GetWithAnswersAndStepsAsync(orderId, ct);
    if (order is null || order.Status != OrderStatus.Received || order.Steps.Any(s => s.Status != StepStatus.Received))
      return false;

    var environments = flowService.GetEnvironments(order.Answers);
    await PublishFirstCommandAsync(order, order.IntegrationType.Name, environments, ct);
    await MarkFirstStepDispatchedAsync(order.Id, ct);
    return true;
  }

  private Task PublishFirstCommandAsync(Order order, string integrationName,
    IReadOnlyList<ApimEnvironmentName> environments, CancellationToken ct)
  {
    var message = new CreateSubscriptionMessage(order.Id, integrationName, order.PartnerName, environments,
      order.RequestedBy, order.CreatedAt);
    return messagePublisher.PublishAsync(ServiceBusPublisher.EventTypes.CreateSubscription, message,
      $"{order.Id}-{ServiceBusPublisher.EventTypes.CreateSubscription}", null, ct);
  }

  /// <summary>
  /// The stored result of a completed step, read from the database.
  /// </summary>
  public async Task<T> GetStepResultAsync<T>(Guid orderId, string serviceName, CancellationToken ct = default)
  {
    var order = await orderRepo.GetWithStepsAsync(orderId, ct)
                ?? throw new NotFoundException($"Order {orderId} not found");
    var step = order.Steps.FirstOrDefault(s => s.ServiceName == serviceName)
               ?? throw new NotFoundException($"Order {orderId} has no step '{serviceName}'");

    if (step.Status != StepStatus.Completed || string.IsNullOrWhiteSpace(step.Result))
      throw new InvalidOperationException(
        $"Order {orderId}: step '{serviceName}' has no stored result (status {step.Status}).");

    return JsonSerializer.Deserialize<T>(step.Result, new JsonSerializerOptions(JsonSerializerDefaults.Web))
           ?? throw new InvalidOperationException($"Order {orderId}: result of step '{serviceName}' is empty.");
  }

  /// <summary>The order with its integration type, or null.</summary>
  /// <summary>The order with its integration type, or null.</summary>
  public async Task<Order?> GetOrderInfoAsync(Guid orderId, CancellationToken ct = default)
  {
    return await orderRepo.GetByIdAsync(orderId, ct);
  }

  /// <summary>The orders placed by the given user with steps, results and answers, newest first.</summary>
  /// <summary>The orders placed by the given user with steps, results and answers, newest first.</summary>
  public async Task<IReadOnlyList<OrderStatusDto>> GetOrderStatusAsync(string? requestedBy)
  {
    if (string.IsNullOrWhiteSpace(requestedBy))
      throw new ArgumentException("RequestedBy is required.");
    var toReturn = new List<OrderStatusDto>();
    var orders = await orderRepo.GetByRequestedBy(requestedBy);

    foreach (var order in orders)
    {
      var stepsToReturn = order.Steps.Select(step =>
        {
          var info = OrderStepCatalog.Describe(step.ServiceName);
          return new OrderStepStatus(step.Id, step.StepOrder, step.ServiceName, info.DisplayName, info.Description,
            step.Status.ToString(), step.UserMessage);
        })
        .ToList();
      
      var questionHistory = order.Answers.Select(answer => new QuestionHistoryDto(answer.QuestionText, answer.Value)).ToList();

      var orderToReturn = new OrderStatusDto(order.Id, order.IntegrationType.Name, order.RequestedBy, order.PartnerName,
        order.CreatedAt, order.Status.ToString(), stepsToReturn, OrderResultMapper.Map(order),questionHistory);
      toReturn.Add(orderToReturn);
    }

    return toReturn;
  }

  /// <summary>
  /// Applies a worker's result to the step and the order: completes or fails the step and starts the next one. A
  /// message that does not fit the current state is ignored.
  /// </summary>
  /// <summary>
  /// Applies a worker's result to the step and the order: completes or fails the step and starts the next one. A
  /// message that does not fit the current state is ignored.
  /// </summary>
  public async Task<StepUpdateResult> ApplyStepUpdateAsync(OrderStepUpdated message, CancellationToken ct = default)
  {
    var order = await orderRepo.GetTrackedWithStepsAsync(message.OrderId, ct)
                ?? throw new NotFoundException($"Order {message.OrderId} not found");
    var integrationName = order.IntegrationType.Name;

    var step = order.Steps.FirstOrDefault(s => s.ServiceName == message.ServiceName)
               ?? throw new NotFoundException($"Order {message.OrderId} has no step '{message.ServiceName}'");

    var target = message.Succeeded ? StepStatus.Completed : StepStatus.Failed;

    // The same update again: returns the outcome of the saved state.
    if (step.Status == target)
      return Replay(order, step, message, integrationName);

    if (!StatusTransitions.CanMove(step.Status, target))
      return new StepUpdateResult(StepUpdateOutcome.Ignored, integrationName);

    step.Status = target;
    step.Result = message.Result?.GetRawText();
    step.ErrorCode = message.ErrorCode;
    step.UserMessage = message.UserMessage;
    step.UpdatedAt = DateTimeOffset.UtcNow;

    StepUpdateResult result;
    if (!message.Succeeded)
    {
      SetOrderStatus(order, OrderStatus.Failed);
      result = new StepUpdateResult(StepUpdateOutcome.OrderFailed, integrationName, ErrorCode: step.ErrorCode,
        UserMessage: step.UserMessage);
    }
    else
    {
      var next = NextStep(order, step);
      if (next is null)
      {
        SetOrderStatus(order, OrderStatus.Completed);
        result = new StepUpdateResult(StepUpdateOutcome.OrderCompleted, integrationName);
      }
      else
      {
        if (order.Status == OrderStatus.Received)
          SetOrderStatus(order, OrderStatus.InProgress);
        next.Status = StepStatus.InProgress;
        next.UpdatedAt = DateTimeOffset.UtcNow;
        result = new StepUpdateResult(StepUpdateOutcome.Advanced, integrationName, next.ServiceName);
      }
    }

    await uow.SaveChangesAsync(ct);
    return result;
  }

  private async Task MarkFirstStepDispatchedAsync(Guid orderId, CancellationToken ct)
  {
    var order = await orderRepo.GetTrackedWithStepsAsync(orderId, ct);
    if (order is null) return;

    var first = order.Steps.MinBy(s => s.StepOrder);
    if (first is { Status: StepStatus.Received })
    {
      first.Status = StepStatus.InProgress;
      first.UpdatedAt = DateTimeOffset.UtcNow;
    }

    if (order.Status == OrderStatus.Received)
      order.Status = OrderStatus.InProgress;

    try
    {
      await uow.SaveChangesAsync(ct);
    }
    catch (ConcurrencyConflictException)
    {
      // A worker answer has already moved the order on. The mark is dropped.
    }
  }

  /// <summary>Ids of active orders where no step has changed since <paramref name="cutoff"/>.</summary>
  public Task<IReadOnlyList<Guid>> GetIdleOrderIdsAsync(DateTimeOffset cutoff, CancellationToken ct = default) =>
    orderRepo.GetIdsOfActiveOrdersIdleSinceAsync(cutoff, ct);

  /// <summary>
  /// Fails the order if its current step has not changed since <paramref name="cutoff"/>. The steps after it are not started.
  /// </summary>
  /// <returns>The message to publish, or null if the order moved on in the meantime or was changed by someone else.</returns>
  public async Task<OrderFailedMessage?> FailIfTimedOutAsync(Guid orderId, DateTimeOffset cutoff,
    CancellationToken ct = default)
  {
    var order = await orderRepo.GetTrackedWithStepsAsync(orderId, ct);
    if (order is null || order.Status is not (OrderStatus.Received or OrderStatus.InProgress))
      return null;

    // The current step is the first one that has not ended.
    var current = order.Steps
      .Where(s => s.Status is StepStatus.Received or StepStatus.InProgress)
      .MinBy(s => s.StepOrder);
    if (current is null || current.UpdatedAt >= cutoff)
      return null;

    current.Status = StepStatus.Failed;
    current.ErrorCode = StepErrorCodes.Timeout;
    current.UserMessage = StepErrorMessages.Timeout;
    current.UpdatedAt = DateTimeOffset.UtcNow;
    SetOrderStatus(order, OrderStatus.Failed);

    try
    {
      await uow.SaveChangesAsync(ct);
    }
    catch (ConcurrencyConflictException)
    {
      // The worker answered in the meantime. Its answer wins.
      return null;
    }

    return new OrderFailedMessage(order.Id, order.RequestedBy, current.ServiceName, StepErrorCodes.Timeout,
      StepErrorMessages.Timeout);
  }

  private static OrderStep? NextStep(Order order, OrderStep step) =>
    order.Steps.Where(s => s.StepOrder > step.StepOrder).MinBy(s => s.StepOrder);

  /// <summary>
  /// The outcome of an update that is already saved, worked out from the saved state. Ignored when the order has
  /// moved on since.
  /// </summary>
  private static StepUpdateResult Replay(Order order, OrderStep step, OrderStepUpdated message, string integrationName)
  {
    var ignored = new StepUpdateResult(StepUpdateOutcome.Ignored, integrationName);

    if (step.Status == StepStatus.Failed)
    {
      // Only a failure with the stored error code repeats the outcome.
      return order.Status == OrderStatus.Failed && step.ErrorCode == message.ErrorCode
        ? new StepUpdateResult(StepUpdateOutcome.OrderFailed, integrationName, ErrorCode: step.ErrorCode,
          UserMessage: step.UserMessage)
        : ignored;
    }

    var next = NextStep(order, step);
    if (next is null)
      return order.Status == OrderStatus.Completed
        ? new StepUpdateResult(StepUpdateOutcome.OrderCompleted, integrationName)
        : ignored;

    return next.Status == StepStatus.InProgress && order.Status == OrderStatus.InProgress
      ? new StepUpdateResult(StepUpdateOutcome.Advanced, integrationName, next.ServiceName)
      : ignored;
  }

  private static void SetOrderStatus(Order order, OrderStatus status)
  {
    if (!StatusTransitions.CanMove(order.Status, status))
      throw new InvalidOperationException($"Order {order.Id} cannot change from {order.Status} to {status}.");
    order.Status = status;
  }

  private static OrderStep CreateOrderStep(string serviceName, Order order, int stepOrder)
  {
    var orderStep = new OrderStep
    {
      Order = order,
      StepOrder = stepOrder,
      ServiceName = serviceName,
      UpdatedAt = DateTimeOffset.UtcNow,
      Status = StepStatus.Received
    };
    return orderStep;
  }

  private static void Add3PlOrderSteps(Order order)
  {
    order.Steps.Add(CreateOrderStep(OrderStepCatalog.Apim, order, 1));
    order.Steps.Add(CreateOrderStep(OrderStepCatalog.EntraId, order, 2));
    order.Steps.Add(CreateOrderStep(OrderStepCatalog.KeyVault, order, 3));
  }
}
