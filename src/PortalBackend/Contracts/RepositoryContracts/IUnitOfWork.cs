namespace Contracts.RepositoryContracts;

public interface IUnitOfWork
{
  /// <summary>Saves all changes. Throws <see cref="Exceptions.ConcurrencyConflictException"/> if a row was changed in the meantime.</summary>
  /// <summary>Saves all changes. Throws <see cref="Exceptions.ConcurrencyConflictException"/> if a row was changed in the meantime.</summary>
  Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
