using Contracts;
using Contracts.RepositoryContracts;
using DatabaseRepositories.Data;

namespace DatabaseRepositories.RepositoryImplementations;

internal sealed class UnitOfWork(AppDbContext context) : IUnitOfWork
{
    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
        context.SaveChangesAsync(cancellationToken);
}
