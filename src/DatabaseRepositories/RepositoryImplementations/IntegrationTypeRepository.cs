using Entities;
using Microsoft.EntityFrameworkCore;
using RepositoryContracts;

namespace DatabaseRepositories;

public class IntegrationTypeRepository(AppDbContext context) : IIntegrationTypeRepository
{
  public async Task<IntegrationType?> GetByIdAsync(Guid id, CancellationToken ct = default)
  {
    return await context.IntegrationTypes.AsNoTracking().FirstOrDefaultAsync(i => i.Id == id, ct);
  }

  public async Task<IReadOnlyList<IntegrationType>> GetAllAsync(CancellationToken ct = default)
  {
    return await context.IntegrationTypes.AsNoTracking().ToListAsync(ct);
  }

  public async Task<IntegrationType?> GetWithQuestionsByNameAsync(string name, CancellationToken ct = default)
  {
    return await context.IntegrationTypes.AsNoTracking()
      .Include(i => i.Questions)
      .FirstOrDefaultAsync(i => i.Name.Equals(name), ct);
  }
}
