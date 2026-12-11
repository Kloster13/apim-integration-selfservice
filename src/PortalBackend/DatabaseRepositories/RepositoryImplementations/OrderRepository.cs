using Entities;
using Entities.Enums;
using Microsoft.EntityFrameworkCore;
using Contracts;
using Contracts.RepositoryContracts;
using DatabaseRepositories.Data;

namespace DatabaseRepositories.RepositoryImplementations;

public class OrderRepository(AppDbContext context) : IOrderRepository
{
  /// <inheritdoc/>
  /// <inheritdoc/>
  public Task<Order?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
    context.Orders.AsNoTracking().Include(x => x.IntegrationType).FirstOrDefaultAsync(x => x.Id == id, ct);

  /// <inheritdoc/>
  /// <inheritdoc/>
  public Task<Order?> GetTrackedByIdAsync(Guid id, CancellationToken ct = default) =>
    context.Orders.FirstOrDefaultAsync(x => x.Id == id, ct);

  /// <inheritdoc/>
  /// <inheritdoc/>
  public async Task<IReadOnlyList<Order>> GetAllAsync(CancellationToken ct = default) =>
    await context.Orders.AsNoTracking().ToListAsync(ct);

  /// <inheritdoc/>
  /// <inheritdoc/>
  public Task<Order?> GetTrackedWithStepsAsync(Guid id, CancellationToken ct = default) =>
    context.Orders.Include(x => x.IntegrationType).Include(x => x.Steps).FirstOrDefaultAsync(x => x.Id == id, ct);

  /// <inheritdoc/>
  /// <inheritdoc/>
  public Task<Order?> GetWithStepsAsync(Guid id, CancellationToken ct = default) =>
    context.Orders.AsNoTracking().Include(x => x.Steps).FirstOrDefaultAsync(x => x.Id == id, ct);

  /// <inheritdoc/>
  /// <inheritdoc/>
  public Task<Order?> GetWithAnswersAsync(Guid id, CancellationToken ct = default) =>
    context.Orders.AsNoTracking().Include(x => x.Answers).FirstOrDefaultAsync(x => x.Id == id, ct);

  /// <inheritdoc/>
  /// <inheritdoc/>
  public Task<Order?> GetWithAnswersAndStepsAsync(Guid id, CancellationToken ct = default) =>
    context.Orders.AsNoTracking()
      .AsSplitQuery()
      .Include(x => x.IntegrationType)
      .Include(x => x.Answers)
      .Include(x => x.Steps)
      .FirstOrDefaultAsync(x => x.Id == id, ct);

  /// <inheritdoc/>
  /// <inheritdoc/>
  public Task<Order> CreateOrderAsync(Order order, CancellationToken ct)
  {
    context.Orders.Add(order);
    return Task.FromResult(order);
  }

  /// <inheritdoc/>
  /// <inheritdoc/>
  public async Task<IReadOnlyList<Order>> GetByRequestedBy(string requestedByMail, CancellationToken ct = default) =>
    await context.Orders.AsNoTracking()
      .Include(x => x.Steps)
      .Include(x=>x.IntegrationType)
      .Include(x=>x.Answers)
      .Where(o => o.RequestedBy == requestedByMail)
      .AsSplitQuery()
      .OrderByDescending(o => o.CreatedAt).ToListAsync(ct);

  /// <inheritdoc/>
  /// <inheritdoc/>
  public async Task<IReadOnlyList<Guid>> GetIdsOfActiveOrdersIdleSinceAsync(DateTimeOffset cutoff,
    CancellationToken ct = default) =>
    await context.Orders.AsNoTracking()
      .Where(o => o.Status == OrderStatus.Received || o.Status == OrderStatus.InProgress)
      .Where(o => o.Steps.All(s => s.UpdatedAt < cutoff))
      .Select(o => o.Id)
      .ToListAsync(ct);

  /// <inheritdoc/>
  /// <inheritdoc/>
  public async Task<IReadOnlyList<Guid>> GetIdsOfUndispatchedOrdersAsync(DateTimeOffset createdBefore,
    CancellationToken ct = default) =>
    await context.Orders.AsNoTracking()
      .Where(o => o.Status == OrderStatus.Received && o.CreatedAt < createdBefore)
      .Where(o => o.Steps.All(s => s.Status == StepStatus.Received))
      .Select(o => o.Id)
      .ToListAsync(ct);
}
