using Entities;

namespace Contracts.RepositoryContracts;

public interface IOrderRepository
{
  Task<Order?> GetByIdAsync(Guid id, CancellationToken ct = default);
  Task<Order?> GetTrackedByIdAsync(Guid id, CancellationToken ct = default);
  Task<IReadOnlyList<Order>> GetAllAsync(CancellationToken ct = default);
  Task<Order> CreateOrder(Order order, CancellationToken ct);
}
