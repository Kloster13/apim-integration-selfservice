using Entities;

namespace Contracts.RepositoryContracts;

public interface IOrderRepository
{
  /// <summary>The order with its integration type, not tracked.</summary>
  /// <summary>The order with its integration type, not tracked.</summary>
  Task<Order?> GetByIdAsync(Guid id, CancellationToken ct = default);
  /// <summary>The order, tracked for updates.</summary>
  /// <summary>The order, tracked for updates.</summary>
  Task<Order?> GetTrackedByIdAsync(Guid id, CancellationToken ct = default);
  /// <summary>All orders, not tracked.</summary>
  /// <summary>All orders, not tracked.</summary>
  Task<IReadOnlyList<Order>> GetAllAsync(CancellationToken ct = default);
  /// <summary>The order with its integration type and steps, tracked for updates.</summary>
  /// <summary>The order with its integration type and steps, tracked for updates.</summary>
  Task<Order?> GetTrackedWithStepsAsync(Guid id, CancellationToken ct = default);
  /// <summary>The order with its steps, not tracked.</summary>
  /// <summary>The order with its steps, not tracked.</summary>
  Task<Order?> GetWithStepsAsync(Guid id, CancellationToken ct = default);
  /// <summary>The order with its answers, not tracked.</summary>
  /// <summary>The order with its answers, not tracked.</summary>
  Task<Order?> GetWithAnswersAsync(Guid id, CancellationToken ct = default);

  /// <summary>The order with its integration type, answers and steps, not tracked.</summary>
  Task<Order?> GetWithAnswersAndStepsAsync(Guid id, CancellationToken ct = default);
  /// <summary>Adds the order to the context. It is saved by <see cref="IUnitOfWork.SaveChangesAsync"/>.</summary>
  Task<Order> CreateOrderAsync(Order order, CancellationToken ct);

  /// <summary>The orders placed by the given user with integration type, answers and steps, newest first.</summary>
  Task<IReadOnlyList<Order>> GetByRequestedBy(string requestedByMail, CancellationToken ct = default);

  /// <summary>Ids of orders that are still Received or InProgress and have had no step activity since <paramref name="cutoff"/>.</summary>
  Task<IReadOnlyList<Guid>> GetIdsOfActiveOrdersIdleSinceAsync(DateTimeOffset cutoff, CancellationToken ct = default);

  /// <summary>
  /// Ids of orders created before <paramref name="createdBefore"/> whose first command was never sent: the order and
  /// all its steps are still Received.
  /// </summary>
  Task<IReadOnlyList<Guid>> GetIdsOfUndispatchedOrdersAsync(DateTimeOffset createdBefore, CancellationToken ct = default);
}
