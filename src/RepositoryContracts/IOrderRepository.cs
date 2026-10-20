using Entities;

namespace RepositoryContracts;

public interface IOrderRepository
{
  Task<Order?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
  Task<IReadOnlyList<Order>> GetAllAsync(CancellationToken cancellationToken = default);
}
