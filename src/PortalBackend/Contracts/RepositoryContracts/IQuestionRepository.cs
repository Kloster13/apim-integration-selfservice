using Entities;

namespace Contracts.RepositoryContracts;

public interface IQuestionRepository
{
  Task<Question?> GetByIdAsync(Guid id, CancellationToken ct = default);
}
