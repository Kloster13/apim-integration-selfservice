using Contracts.Exceptions;
using Contracts.RepositoryContracts;
using Entities.Enums;
using Microsoft.Extensions.DependencyInjection;
using PortalBackend.Tests.IntegrationTests.Infrastructure;
using Services;
using static Entities.Enums.StepStatus;

namespace PortalBackend.Tests.IntegrationTests;

/// <summary>
/// The status of an order and of a step is a concurrency token: the consumer and the timeout watchdog both change it,
/// and neither may overwrite the other. Two scopes play the two of them.
/// </summary>
[Collection(DatabaseCollection.Name)]
[Trait("Category", "Integration")]
public class ConcurrencyTests(DatabaseFixture db) : DatabaseTest(db)
{
  [Fact]
  public async Task OrderStatusChangedByBoth_TheSecondSaveIsAConflict()
  {
    var order = await SaveOrderAsync();
    await using var first = Scope();
    await using var second = Scope();
    var firstOrder = await first.ServiceProvider.GetRequiredService<IOrderRepository>().GetTrackedWithStepsAsync(order.Id);
    var secondOrder = await second.ServiceProvider.GetRequiredService<IOrderRepository>().GetTrackedWithStepsAsync(order.Id);

    firstOrder!.Status = OrderStatus.Completed;
    await first.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();

    secondOrder!.Status = OrderStatus.Failed;
    await Assert.ThrowsAsync<ConcurrencyConflictException>(() =>
      second.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync());

    Assert.Equal(1, await Db.CountAsync("orders", $"id = '{order.Id}' AND status = 'COMPLETED'"));
  }

  [Fact]
  public async Task StepStatusChangedByBoth_TheSecondSaveIsAConflict()
  {
    var order = await SaveOrderAsync();
    await using var first = Scope();
    await using var second = Scope();
    var firstOrder = await first.ServiceProvider.GetRequiredService<IOrderRepository>().GetTrackedWithStepsAsync(order.Id);
    var secondOrder = await second.ServiceProvider.GetRequiredService<IOrderRepository>().GetTrackedWithStepsAsync(order.Id);

    firstOrder!.Steps.Single(s => s.ServiceName == OrderStepCatalog.Apim).Status = Completed;
    await first.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();

    secondOrder!.Steps.Single(s => s.ServiceName == OrderStepCatalog.Apim).Status = Failed;
    await Assert.ThrowsAsync<ConcurrencyConflictException>(() =>
      second.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync());

    Assert.Equal(1, await Db.CountAsync("order_step",
      $"order_id = '{order.Id}' AND service_name = '{OrderStepCatalog.Apim}' AND status = 'COMPLETED'"));
  }

  [Fact]
  public async Task DifferentStepsChangedByEach_BothAreSaved()
  {
    var order = await SaveOrderAsync(OrderStatus.InProgress, [InProgress, InProgress, Received]);
    await using var first = Scope();
    await using var second = Scope();
    var firstOrder = await first.ServiceProvider.GetRequiredService<IOrderRepository>().GetTrackedWithStepsAsync(order.Id);
    var secondOrder = await second.ServiceProvider.GetRequiredService<IOrderRepository>().GetTrackedWithStepsAsync(order.Id);

    firstOrder!.Steps.Single(s => s.ServiceName == OrderStepCatalog.Apim).Status = Completed;
    await first.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
    secondOrder!.Steps.Single(s => s.ServiceName == OrderStepCatalog.EntraId).Status = Completed;
    await second.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();

    Assert.Equal(2, await Db.CountAsync("order_step", $"order_id = '{order.Id}' AND status = 'COMPLETED'"));
  }

  [Fact]
  public async Task OtherChangeAfterAStatusChange_IsAlsoAConflict()
  {
    // The token is checked on every update of the row, not only when the status itself changes.
    var order = await SaveOrderAsync();
    await using var first = Scope();
    await using var second = Scope();
    var firstOrder = await first.ServiceProvider.GetRequiredService<IOrderRepository>().GetTrackedWithStepsAsync(order.Id);
    var secondOrder = await second.ServiceProvider.GetRequiredService<IOrderRepository>().GetTrackedWithStepsAsync(order.Id);

    firstOrder!.Status = OrderStatus.Completed;
    await first.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();

    secondOrder!.PartnerName = "Renamed";
    await Assert.ThrowsAsync<ConcurrencyConflictException>(() =>
      second.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync());
  }
}
