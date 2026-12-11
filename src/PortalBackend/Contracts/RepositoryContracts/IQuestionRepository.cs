using Entities;

namespace Contracts.RepositoryContracts;

public interface IQuestionRepository
{
  /// <summary>The question, not tracked, or null.</summary>
  /// <summary>The question, not tracked, or null.</summary>
  Task<Question?> GetByIdAsync(Guid id, CancellationToken ct = default);
}
