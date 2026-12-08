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
}
