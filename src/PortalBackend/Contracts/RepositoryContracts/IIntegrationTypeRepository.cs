using Entities;

namespace Contracts.RepositoryContracts;

public interface IIntegrationTypeRepository
{
  Task<IntegrationType?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
  Task<IReadOnlyList<IntegrationType>> GetAllAsync(CancellationToken cancellationToken = default);
  Task<IntegrationType?>  GetByIdWithQuestionsAsync(Guid id, CancellationToken ct = default);
  Task<IntegrationType?> GetWithStartQuestionAsync(Guid integrationId, CancellationToken ct = default);
}
