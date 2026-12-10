using System.Text.Json.Nodes;
using Contracts.RepositoryContracts;
using DatabaseRepositories.Data;
using Entities;
using Entities.Enums;
using Messaging.Dtos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PortalBackend.Tests.IntegrationTests.Infrastructure;
using PortalBackend.Tests.TestData;
using Services;
using static Entities.Enums.StepStatus;

namespace PortalBackend.Tests.IntegrationTests;

[Collection(DatabaseCollection.Name)]
[Trait("Category", "Integration")]
public class OrderRepositoryTests(DatabaseFixture db) : DatabaseTest(db)
{
  // ---------- saving and reading ----------

  [Fact]
  public async Task SavedOrder_IsReadBackUnchanged()
  {
    var saved = DbOrders.New(OrderStatus.InProgress, [Completed, InProgress, Received]);
    var apim = saved.Steps.Single(s => s.ServiceName == OrderStepCatalog.Apim);
    apim.Result = TestOrders.ApimResultJson(ApimEnvironmentName.SB);
    var entra = saved.Steps.Single(s => s.ServiceName == OrderStepCatalog.EntraId);
    entra.ErrorCode = "SOME_CODE";
    entra.UserMessage = "Shown to partner";

    await using (var scope = Scope())
    {
      await scope.ServiceProvider.GetRequiredService<IOrderRepository>().CreateOrderAsync(saved, CancellationToken.None);
      await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
    }

    Assert.NotEqual(Guid.Empty, saved.Id);

    await using var readScope = Scope();
    var read = await readScope.ServiceProvider.GetRequiredService<IOrderRepository>().GetTrackedWithStepsAsync(saved.Id);

    Assert.NotNull(read);
    Assert.Equal(saved.RequestedBy, read.RequestedBy);
    Assert.Equal(saved.PartnerName, read.PartnerName);
    Assert.Equal(saved.CreatedAt, read.CreatedAt);
    Assert.Equal(OrderStatus.InProgress, read.Status);
    Assert.Equal("3PL", read.IntegrationType.Name);

    Assert.Equal([Completed, InProgress, Received], read.Steps.OrderBy(s => s.StepOrder).Select(s => s.Status));
    var readApim = read.Steps.Single(s => s.ServiceName == OrderStepCatalog.Apim);
    Assert.True(JsonNode.DeepEquals(JsonNode.Parse(apim.Result), JsonNode.Parse(readApim.Result!)));
    Assert.Equal(apim.UpdatedAt, readApim.UpdatedAt);
    var readEntra = read.Steps.Single(s => s.ServiceName == OrderStepCatalog.EntraId);
    Assert.Equal("SOME_CODE", readEntra.ErrorCode);
    Assert.Equal("Shown to partner", readEntra.UserMessage);
  }

  [Fact]
  public async Task EnumsAreStoredWithTheirDatabaseLabels()
  {
    var order = await SaveOrderAsync(OrderStatus.InProgress, [Completed, InProgress, Received]);

    Assert.Equal(1, await Db.CountAsync("orders", $"id = '{order.Id}' AND status = 'IN_PROGRESS'"));
    Assert.Equal(1, await Db.CountAsync("order_step", $"order_id = '{order.Id}' AND status = 'COMPLETED'"));
  }

  [Fact]
  public async Task GetWithAnswers_ReturnsTheAnswers()
  {
    var order = await SaveOrderAsync();

    await using var scope = Scope();
    var read = await scope.ServiceProvider.GetRequiredService<IOrderRepository>().GetWithAnswersAsync(order.Id);

    Assert.Equal(2, read!.Answers.Count);
    Assert.Contains(read.Answers, a => a.QuestionId == QuestionIds.ThreePlPartnerId && a.Value == TestOrders.PartnerId);
  }

  [Fact]
  public async Task GetById_IncludesTheIntegrationType()
  {
    var order = await SaveOrderAsync();

    await using var scope = Scope();
    var read = await scope.ServiceProvider.GetRequiredService<IOrderRepository>().GetByIdAsync(order.Id);

    Assert.Equal("3PL", read!.IntegrationType.Name);
  }

  [Fact]
  public async Task UnknownOrder_ReturnsNull()
  {
    await using var scope = Scope();
    var repo = scope.ServiceProvider.GetRequiredService<IOrderRepository>();
    var unknown = Guid.NewGuid();

    Assert.Null(await repo.GetByIdAsync(unknown));
    Assert.Null(await repo.GetTrackedByIdAsync(unknown));
    Assert.Null(await repo.GetTrackedWithStepsAsync(unknown));
    Assert.Null(await repo.GetWithStepsAsync(unknown));
    Assert.Null(await repo.GetWithAnswersAsync(unknown));
  }

  [Fact]
  public async Task GetAll_ReturnsEveryOrder()
  {
    await SaveOrderAsync();
    await SaveOrderAsync(requestedBy: "other@example.com");

    await using var scope = Scope();
    Assert.Equal(2, (await scope.ServiceProvider.GetRequiredService<IOrderRepository>().GetAllAsync()).Count);
  }

  // ---------- tracking ----------

  [Fact]
  public async Task TrackedQueries_AreTracked_AndTheOthersAreNot()
  {
    var order = await SaveOrderAsync();

    await using var scope = Scope();
    var repo = scope.ServiceProvider.GetRequiredService<IOrderRepository>();
    var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

    Assert.Equal(EntityState.Detached, context.Entry((await repo.GetByIdAsync(order.Id))!).State);
    Assert.Equal(EntityState.Detached, context.Entry((await repo.GetWithStepsAsync(order.Id))!).State);
    Assert.Equal(EntityState.Detached, context.Entry((await repo.GetWithAnswersAsync(order.Id))!).State);
    Assert.Equal(EntityState.Unchanged, context.Entry((await repo.GetTrackedByIdAsync(order.Id))!).State);

    var tracked = await repo.GetTrackedWithStepsAsync(order.Id);
    Assert.Equal(EntityState.Unchanged, context.Entry(tracked!).State);
    Assert.All(tracked!.Steps, s => Assert.Equal(EntityState.Unchanged, context.Entry(s).State));
  }

  [Fact]
  public async Task ChangesToATrackedOrder_AreSaved()
  {
    var order = await SaveOrderAsync();

    await using (var scope = Scope())
    {
      var tracked = await scope.ServiceProvider.GetRequiredService<IOrderRepository>().GetTrackedWithStepsAsync(order.Id);
      tracked!.Status = OrderStatus.Completed;
      tracked.Steps.Single(s => s.StepOrder == 1).Status = Completed;
      await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
    }

    Assert.Equal(1, await Db.CountAsync("orders", $"id = '{order.Id}' AND status = 'COMPLETED'"));
    Assert.Equal(1, await Db.CountAsync("order_step", $"order_id = '{order.Id}' AND step_order = 1 AND status = 'COMPLETED'"));
  }

  // ---------- orders of a user ----------

  [Fact]
  public async Task GetByRequestedBy_ReturnsOnlyTheUsersOrdersNewestFirst()
  {
    var older = await SaveOrderAsync(createdAt: TestOrders.CreatedAt);
    var newer = await SaveOrderAsync(createdAt: TestOrders.CreatedAt.AddDays(1));
    await SaveOrderAsync(requestedBy: "other@example.com");

    await using var scope = Scope();
    var orders = await scope.ServiceProvider.GetRequiredService<IOrderRepository>()
      .GetByRequestedBy(TestOrders.RequestedBy);

    Assert.Equal([newer.Id, older.Id], orders.Select(o => o.Id));
    Assert.All(orders, o =>
    {
      Assert.Equal(3, o.Steps.Count);
      Assert.Equal("3PL", o.IntegrationType.Name);
    });
  }

  [Fact]
  public async Task GetByRequestedBy_UnknownUser_ReturnsNothing()
  {
    await SaveOrderAsync();

    await using var scope = Scope();
    Assert.Empty(await scope.ServiceProvider.GetRequiredService<IOrderRepository>().GetByRequestedBy("nobody@example.com"));
  }

  // ---------- idle orders ----------

  [Fact]
  public async Task IdleOrders_AreActiveOrdersWithNoStepChangedSinceTheCutoff()
  {
    var now = DateTimeOffset.UtcNow;
    var cutoff = now.AddMinutes(-15);
    var longAgo = now.AddHours(-1);

    var inProgressIdle = await SaveOrderAsync(OrderStatus.InProgress, [InProgress, Received, Received], longAgo);
    var receivedIdle = await SaveOrderAsync(OrderStatus.Received, [Received, Received, Received], longAgo);
    await SaveOrderAsync(OrderStatus.Completed, [Completed, Completed, Completed], longAgo);
    await SaveOrderAsync(OrderStatus.Failed, [Failed, Received, Received], longAgo);
    await SaveOrderAsync(OrderStatus.InProgress, [InProgress, Received, Received], now);

    // One step changed recently: the order is not idle, even though the other steps are old.
    var partlyRecent = await SaveOrderAsync(OrderStatus.InProgress, [Completed, InProgress, Received], longAgo);
    await Db.ExecuteAsync(
      $"UPDATE {Db.Table("order_step")} SET updated_at = now() WHERE order_id = '{partlyRecent.Id}' AND step_order = 2");

    await using var scope = Scope();
    var ids = await scope.ServiceProvider.GetRequiredService<IOrderRepository>()
      .GetIdsOfActiveOrdersIdleSinceAsync(cutoff);

    Assert.Equal(new[] { inProgressIdle.Id, receivedIdle.Id }.Order(), ids.Order());
  }

  [Fact]
  public async Task IdleOrders_None_ReturnsEmpty()
  {
    await SaveOrderAsync(updatedAt: DateTimeOffset.UtcNow);

    await using var scope = Scope();
    Assert.Empty(await scope.ServiceProvider.GetRequiredService<IOrderRepository>()
      .GetIdsOfActiveOrdersIdleSinceAsync(DateTimeOffset.UtcNow.AddMinutes(-15)));
  }

  // ---------- orders whose first command was never sent ----------

  [Fact]
  public async Task UndispatchedOrders_AreReceivedOrdersCreatedBeforeTheCutoffWithNoStepStarted()
  {
    var now = DateTimeOffset.UtcNow;
    var cutoff = now.AddMinutes(-1);
    var longAgo = now.AddHours(-1);

    var undispatched = await SaveOrderAsync(OrderStatus.Received, [Received, Received, Received], createdAt: longAgo);
    await SaveOrderAsync(OrderStatus.Received, [Received, Received, Received], createdAt: now); // may still be sending
    await SaveOrderAsync(OrderStatus.InProgress, [InProgress, Received, Received], createdAt: longAgo);
    await SaveOrderAsync(OrderStatus.Failed, [Failed, Received, Received], createdAt: longAgo);
    await SaveOrderAsync(OrderStatus.Completed, [Completed, Completed, Completed], createdAt: longAgo);
    // Inconsistent, but not something to send again: one step has already moved.
    await SaveOrderAsync(OrderStatus.Received, [InProgress, Received, Received], createdAt: longAgo);

    await using var scope = Scope();
    var ids = await scope.ServiceProvider.GetRequiredService<IOrderRepository>()
      .GetIdsOfUndispatchedOrdersAsync(cutoff);

    Assert.Equal([undispatched.Id], ids);
  }

  [Fact]
  public async Task GetWithAnswersAndSteps_ReturnsTheTypeAnswersAndStepsUntracked()
  {
    var order = await SaveOrderAsync(OrderStatus.Received, [Received, Received, Received]);

    await using var scope = Scope();
    var read = await scope.ServiceProvider.GetRequiredService<IOrderRepository>().GetWithAnswersAndStepsAsync(order.Id);

    Assert.Equal("3PL", read!.IntegrationType.Name);
    Assert.Equal(2, read.Answers.Count);
    Assert.Equal(3, read.Steps.Count);
    Assert.Empty(scope.ServiceProvider.GetRequiredService<AppDbContext>().ChangeTracker.Entries());
  }
}
