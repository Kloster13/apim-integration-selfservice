using Entities;

namespace RepositoryContracts;

public interface IQuestionRepository
{
  Task<Question?> GetByIdAsync(Guid id, CancellationToken ct = default);
}
