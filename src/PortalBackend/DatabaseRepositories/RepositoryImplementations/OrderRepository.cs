using Entities;
using Microsoft.EntityFrameworkCore;
using Contracts;
using Contracts.RepositoryContracts;
using DatabaseRepositories.Data;

namespace DatabaseRepositories.RepositoryImplementations;

public class OrderRepository(AppDbContext context) : IOrderRepository
{
  public Task<Order?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
    context.Orders.AsNoTracking().Include(x => x.IntegrationType).FirstOrDefaultAsync(x => x.Id == id, ct);

  public Task<Order?> GetTrackedByIdAsync(Guid id, CancellationToken ct = default) =>
    context.Orders.FirstOrDefaultAsync(x => x.Id == id, ct);

  public async Task<IReadOnlyList<Order>> GetAllAsync(CancellationToken ct = default) =>
    await context.Orders.AsNoTracking().ToListAsync(ct);

  public Task<Order?> GetTrackedWithStepsAsync(Guid id, CancellationToken ct = default) =>
    context.Orders.Include(x => x.IntegrationType).Include(x => x.Steps).FirstOrDefaultAsync(x => x.Id == id, ct);

  public Task<Order?> GetWithStepsAsync(Guid id, CancellationToken ct = default) =>
    context.Orders.AsNoTracking().Include(x => x.Steps).FirstOrDefaultAsync(x => x.Id == id, ct);

  public Task<Order?> GetWithAnswersAsync(Guid id, CancellationToken ct = default) =>
    context.Orders.AsNoTracking().Include(x => x.Answers).FirstOrDefaultAsync(x => x.Id == id, ct);

  public Task<Order> CreateOrderAsync(Order order, CancellationToken ct)
  {
    context.Orders.Add(order);
    return Task.FromResult(order);
  }

  public async Task<IReadOnlyList<Order>> GetByRequestedBy(string requestedByMail, CancellationToken ct = default) =>
    await context.Orders.AsNoTracking()
      .Include(x => x.Steps)
      .Include(x=>x.IntegrationType)
      .Where(o => o.RequestedBy == requestedByMail)
      .OrderByDescending(o => o.CreatedAt).ToListAsync(ct);
}
