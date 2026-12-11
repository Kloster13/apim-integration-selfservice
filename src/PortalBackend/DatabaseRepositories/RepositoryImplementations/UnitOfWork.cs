using Contracts.Exceptions;
using Contracts.RepositoryContracts;
using DatabaseRepositories.Data;
using Microsoft.EntityFrameworkCore;

namespace DatabaseRepositories.RepositoryImplementations;

internal sealed class UnitOfWork(AppDbContext context) : IUnitOfWork
{
  /// <inheritdoc/>
  /// <inheritdoc/>
  public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
  {
    try
    {
      return await context.SaveChangesAsync(cancellationToken);
    }
    catch (DbUpdateConcurrencyException e)
    {
      throw new ConcurrencyConflictException("The data was changed by someone else while it was being saved.", e);
    }
  }
}
