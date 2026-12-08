using System.Text.Json;
using Entities;
using Entities.Enums;
using Contracts.Exceptions;
using Contracts.RepositoryContracts;
using Messaging;
using Messaging.Contracts;
using Messaging.Dtos;
using Messaging.Dtos.ServiceBusMessages;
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

public record StepUpdateResult(StepUpdateOutcome Outcome, string IntegrationName, string? NextServiceName = null);

public class OrderService(
  IOrderRepository orderRepo,
  FlowService flowService,
  IUnitOfWork uow,
  IOrderMessagePublisher messagePublisher)
{
  public async Task<OrderConfirmationResponse> CreateOrderAsync(CreateOrderRequest request,
    CancellationToken ct = default)
  {
    if (string.IsNullOrWhiteSpace(request.RequestedBy))
      throw new ArgumentException("RequestedBy is required.");

    var flow = await flowService.ValidateCompletedFlowAsync(request.IntegrationId, request.Answers, ct);
    var type = flow.Type;

    if (type.Id != IntegrationTypeIds.ThreePl)
      throw new NotSupportedException($"No integration found for: {type.Name}");

    var partnerName = flowService.GetPartnerName(flow.Answers);

    var orderToCreate = new Order
    {
      IntegrationTypeId = request.IntegrationId,
      RequestedBy = request.RequestedBy,
      PartnerName = partnerName,
      CreatedAt = DateTimeOffset.UtcNow,
      Status = OrderStatus.Received,
      Answers = flow.Answers
    };
    Add3PLOrderSteps(orderToCreate);

    await orderRepo.CreateOrderAsync(orderToCreate, ct);
    await uow.SaveChangesAsync(ct);

    IReadOnlyList<ApimEnvironmentName> names = [ApimEnvironmentName.SB]; // TODO get from frontend

    var message = new CreateSubscriptionMessage(orderToCreate.Id, type.Name, orderToCreate.PartnerName, names,
      orderToCreate.RequestedBy);
    await messagePublisher.PublishAsync(ServiceBusPublisher.EventTypes.CreateSubscription, message,
      $"{orderToCreate.Id}-{nameof(message.GetType)}", null, ct);

    await MarkFirstStepDispatchedAsync(orderToCreate.Id, ct);

    return new OrderConfirmationResponse(orderToCreate.Id);
  }

  /// <summary>
  /// The stored result of a completed step, read from the database. A step that needs something from an earlier
  /// step asks for it here, so it does not depend on which step finished last.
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

  public async Task<Order?> GetOrderInfoAsync(Guid orderId, CancellationToken ct = default)
  {
    return await orderRepo.GetByIdAsync(orderId, ct);
  }

  public async Task<IReadOnlyList<OrderStatusDto>> GetOrderStatusAsync(string? requestedBy)
  {
    if (string.IsNullOrWhiteSpace(requestedBy))
      throw new ArgumentException("RequestedBy is required.");
    var toReturn = new List<OrderStatusDto>();
    var orders = await orderRepo.GetByRequestedBy(requestedBy);

    foreach (var order in orders)
    {
      var stepsToReturn = order.Steps.Select(step =>
          new OrderStepStatus(step.Id, step.StepOrder, step.ServiceName, step.Status.ToString(), step.UserMessage))
        .ToList();
      var orderToReturn = new OrderStatusDto(order.Id, order.IntegrationType.Name, order.RequestedBy, order.PartnerName,
        order.CreatedAt, order.Status.ToString(), stepsToReturn);
      toReturn.Add(orderToReturn);
    }

    return toReturn;
  }

  public async Task<StepUpdateResult> ApplyStepUpdateAsync(OrderStepUpdated message, CancellationToken ct = default)
  {
    var order = await orderRepo.GetTrackedWithStepsAsync(message.OrderId, ct)
                ?? throw new NotFoundException($"Order {message.OrderId} not found");
    var integrationName = order.IntegrationType.Name;

    var step = order.Steps.FirstOrDefault(s => s.ServiceName == message.ServiceName)
               ?? throw new NotFoundException($"Order {message.OrderId} has no step '{message.ServiceName}'");

    var target = message.Succeeded ? StepStatus.Completed : StepStatus.Failed;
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
      result = new StepUpdateResult(StepUpdateOutcome.OrderFailed, integrationName);
    }
    else
    {
      var next = order.Steps.Where(s => s.StepOrder > step.StepOrder).MinBy(s => s.StepOrder);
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
    await uow.SaveChangesAsync(ct);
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

  private void Add3PLOrderSteps(Order order)
  {
    order.Steps.Add(CreateOrderStep("apim-service", order, 1));
    order.Steps.Add(CreateOrderStep("entra-id-service", order, 2));
    order.Steps.Add(CreateOrderStep("key-vault-service", order, 3));
  }
}
