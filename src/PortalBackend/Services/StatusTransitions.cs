using Entities.Enums;

namespace Services;

/// <summary>
/// Allowed status changes: Received -> InProgress -> Completed, and Failed from Received or InProgress.
/// A result may also arrive while still Received, because the InProgress mark is saved after the command is published
/// and a fast worker can answer first.
/// </summary>
internal static class StatusTransitions
{
  public static bool CanMove(OrderStatus from, OrderStatus to) => from switch
  {
    OrderStatus.Received => true,
    OrderStatus.InProgress => to is OrderStatus.Completed or OrderStatus.Failed,
    _ => false
  } && from != to;

  public static bool CanMove(StepStatus from, StepStatus to) => from switch
  {
    StepStatus.Received => true,
    StepStatus.InProgress => to is StepStatus.Completed or StepStatus.Failed,
    _ => false
  } && from != to;
}
