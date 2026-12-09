using Entities;

namespace Contracts.RepositoryContracts;

public interface IOrderRepository
{
  Task<Order?> GetByIdAsync(Guid id, CancellationToken ct = default);
  Task<Order?> GetTrackedByIdAsync(Guid id, CancellationToken ct = default);
  Task<IReadOnlyList<Order>> GetAllAsync(CancellationToken ct = default);
  Task<Order?> GetTrackedWithStepsAsync(Guid id, CancellationToken ct = default);
  Task<Order?> GetWithStepsAsync(Guid id, CancellationToken ct = default);
  Task<Order?> GetWithAnswersAsync(Guid id, CancellationToken ct = default);
  Task<Order> CreateOrderAsync(Order order, CancellationToken ct);
  public Task<IReadOnlyList<Order>> GetByRequestedBy(string requestedByMail, CancellationToken ct = default);

  /// <summary>Ids of orders that are still Received or InProgress and have had no step activity since <paramref name="cutoff"/>.</summary>
  Task<IReadOnlyList<Guid>> GetIdsOfActiveOrdersIdleSinceAsync(DateTimeOffset cutoff, CancellationToken ct = default);
}
