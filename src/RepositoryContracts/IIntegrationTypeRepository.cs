using Entities;

namespace RepositoryContracts;

public interface IIntegrationTypeRepository
{
  Task<IntegrationType?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
  Task<IReadOnlyList<IntegrationType>> GetAllAsync(CancellationToken cancellationToken = default);
  Task<IntegrationType?>  GetWithQuestionsByNameAsync(string name, CancellationToken ct = default);
}
