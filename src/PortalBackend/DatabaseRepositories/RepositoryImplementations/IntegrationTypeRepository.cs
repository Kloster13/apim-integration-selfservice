using Entities;
using Microsoft.EntityFrameworkCore;
using Contracts;
using Contracts.RepositoryContracts;
using DatabaseRepositories.Data;

namespace DatabaseRepositories.RepositoryImplementations;

public class IntegrationTypeRepository(AppDbContext context) : IIntegrationTypeRepository
{
  /// <inheritdoc/>
  /// <inheritdoc/>
  public async Task<IntegrationType?> GetByIdAsync(Guid id, CancellationToken ct = default)
  {
    return await context.IntegrationTypes.AsNoTracking().FirstOrDefaultAsync(i => i.Id == id, ct);
  }

  /// <inheritdoc/>
  /// <inheritdoc/>
  public async Task<IReadOnlyList<IntegrationType>> GetAllAsync(CancellationToken ct = default)
  {
    return await context.IntegrationTypes.AsNoTracking().ToListAsync(ct);
  }

  /// <inheritdoc/>
  /// <inheritdoc/>
  public async Task<IntegrationType?> GetByIdWithQuestionsAsync(Guid id, CancellationToken ct = default)
  {
    return await context.IntegrationTypes.AsNoTracking()
      .AsNoTracking()
      .AsSplitQuery()
      .Include(x => x.Questions.OrderBy(q => q.QuestionOrder))
      .ThenInclude(q => q.AnswerOptions)
      .Include(x => x.Questions)
      .ThenInclude(q => q.OutgoingTransitions)
      .FirstOrDefaultAsync(x => x.Id == id, ct);
  }

  /// <inheritdoc/>
  /// <inheritdoc/>
  public async Task<IntegrationType?> GetWithStartQuestionAsync(Guid integrationId, CancellationToken ct = default)
  {
    return await context.IntegrationTypes
      .AsNoTracking()
      .AsSplitQuery()
      .Include(x=>x.Questions.Where(q=>q.IsStart))
      .ThenInclude(q => q.AnswerOptions)
      .SingleOrDefaultAsync((x=>x.Id==integrationId), ct);
  }
  
}
