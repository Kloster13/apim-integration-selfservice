using Entities;
using Microsoft.EntityFrameworkCore;
using RepositoryContracts;

namespace DatabaseRepositories;

internal sealed class IntegrationTypeRepository(AppDbContext context) : IIntegrationTypeRepository
{
    public Task<IntegrationType?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.IntegrationTypes.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<IReadOnlyList<IntegrationType>> GetAllAsync(CancellationToken cancellationToken = default) =>
        await context.IntegrationTypes.AsNoTracking().ToListAsync(cancellationToken);
}
