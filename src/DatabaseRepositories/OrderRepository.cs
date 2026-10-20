using Entities;
using Microsoft.EntityFrameworkCore;
using RepositoryContracts;

namespace DatabaseRepositories;

internal sealed class OrderRepository(AppDbContext context) : IOrderRepository
{
    public Task<Order?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.Orders.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Order>> GetAllAsync(CancellationToken cancellationToken = default) =>
        await context.Orders.AsNoTracking().ToListAsync(cancellationToken);
}
