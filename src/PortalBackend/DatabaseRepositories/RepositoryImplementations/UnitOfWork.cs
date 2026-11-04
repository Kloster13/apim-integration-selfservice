using Contracts;
using Contracts.RepositoryContracts;

namespace DatabaseRepositories.RepositoryImplementations;

internal sealed class UnitOfWork(AppDbContext context) : IUnitOfWork
{
    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
        context.SaveChangesAsync(cancellationToken);
}
