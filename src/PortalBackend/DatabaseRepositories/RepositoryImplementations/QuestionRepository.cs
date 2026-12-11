using Entities;
using Microsoft.EntityFrameworkCore;
using Contracts;
using Contracts.RepositoryContracts;
using DatabaseRepositories.Data;

namespace DatabaseRepositories.RepositoryImplementations;

public class QuestionRepository(AppDbContext context) : IQuestionRepository
{
  /// <inheritdoc/>
  /// <inheritdoc/>
  public async Task<Question?> GetByIdAsync(Guid id, CancellationToken ct = default)
  {
    return await context.Questions.AsNoTracking().FirstOrDefaultAsync(q => q.Id == id, ct);
  }
}
