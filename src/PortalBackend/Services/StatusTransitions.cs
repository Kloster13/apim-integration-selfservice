using Entities.Enums;

namespace Services;

/// <summary>
/// Allowed status changes: Received -> InProgress -> Completed, and Failed from Received or InProgress.
/// Completed and Failed are also allowed from Received.
/// </summary>
internal static class StatusTransitions
{
  /// <summary>Whether an order may change from <paramref name="from"/> to <paramref name="to"/>.</summary>
  /// <summary>Whether an order may change from <paramref name="from"/> to <paramref name="to"/>.</summary>
  public static bool CanMove(OrderStatus from, OrderStatus to) => from switch
  {
    OrderStatus.Received => true,
    OrderStatus.InProgress => to is OrderStatus.Completed or OrderStatus.Failed,
    _ => false
  } && from != to;

  /// <summary>Whether a step may change from <paramref name="from"/> to <paramref name="to"/>.</summary>
  /// <summary>Whether a step may change from <paramref name="from"/> to <paramref name="to"/>.</summary>
  public static bool CanMove(StepStatus from, StepStatus to) => from switch
  {
    StepStatus.Received => true,
    StepStatus.InProgress => to is StepStatus.Completed or StepStatus.Failed,
    _ => false
  } && from != to;
}
