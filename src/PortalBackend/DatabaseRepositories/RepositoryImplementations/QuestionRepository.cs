using Entities;
using Microsoft.EntityFrameworkCore;
using RepositoryContracts;

namespace DatabaseRepositories.RepositoryImplementations;

public class QuestionRepository(AppDbContext context) : IQuestionRepository
{
  public async Task<Question?> GetByIdAsync(Guid id, CancellationToken ct = default)
  {
    return await context.Questions.AsNoTracking().FirstOrDefaultAsync(q => q.Id == id, ct);
  }
}
