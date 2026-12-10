using Contracts.RepositoryContracts;
using Entities;
using Entities.Enums;
using Microsoft.Extensions.DependencyInjection;
using PortalBackend.Tests.TestData;
using Services;
using Services.Dtos;

namespace PortalBackend.Tests.IntegrationTests.Infrastructure;

/// <summary>
/// Base for the database tests. Before each test the test tables are emptied and the real seed data is loaded.
/// Each test class must have <c>[Collection(DatabaseCollection.Name)]</c>, so the tests share one set of tables and
/// run one at a time.
/// </summary>
public abstract class DatabaseTest(DatabaseFixture db) : IAsyncLifetime, IDisposable
{
  protected DatabaseFixture Db { get; } = db;
  protected PublisherSpy Publisher { get; } = new();

  private ServiceProvider? services;
  protected ServiceProvider Services => services ??= Db.CreateServices(Publisher.Object);

  /// <summary>Loads the seed data before each test. Turn off for tests that start from empty tables.</summary>
  protected virtual bool Seed => true;

  public async Task InitializeAsync()
  {
    await Db.ResetAsync();
    if (Seed)
      await Db.SeedAsync();
  }

  public Task DisposeAsync() => Task.CompletedTask;

  public void Dispose()
  {
    services?.Dispose();
    GC.SuppressFinalize(this);
  }

  /// <summary>A new unit of work, as one request or one Service Bus message gets in the portal.</summary>
  protected AsyncServiceScope Scope() => Services.CreateAsyncScope();

  /// <summary>Saves an order directly with the given state, in its own unit of work.</summary>
  protected async Task<Order> SaveOrderAsync(
    OrderStatus status = OrderStatus.InProgress,
    StepStatus[]? steps = null,
    DateTimeOffset? updatedAt = null,
    string requestedBy = TestOrders.RequestedBy,
    DateTimeOffset? createdAt = null)
  {
    var order = DbOrders.New(status, steps, updatedAt, requestedBy, createdAt);
    await using var scope = Scope();
    await scope.ServiceProvider.GetRequiredService<IOrderRepository>().CreateOrderAsync(order, CancellationToken.None);
    await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
    return order;
  }

  /// <summary>
  /// Answers for the seeded 3PL flow. The option ids are looked up in the seed data by their value, so the tests do not
  /// depend on the seed's internal ids.
  /// </summary>
  protected async Task<List<QuestionAnswerDto>> ThreePlAnswersAsync(bool pushWithOAuth = false)
  {
    await using var scope = Scope();
    var type = await scope.ServiceProvider.GetRequiredService<IIntegrationTypeRepository>()
                 .GetByIdWithQuestionsAsync(IntegrationTypeIds.ThreePl)
               ?? throw new InvalidOperationException("The 3PL type is not seeded.");

    QuestionAnswerDto Choice(Guid questionId, string value) => new(questionId, type.Questions
      .Single(q => q.Id == questionId).AnswerOptions.Single(o => o.Value == value).Id, null);
    QuestionAnswerDto ChoiceByText(string questionText, string value) =>
      Choice(type.Questions.Single(q => q.Text.StartsWith(questionText)).Id, value);
    QuestionAnswerDto Text(Guid questionId, string value) => new(questionId, null, value);

    var answers = new List<QuestionAnswerDto>
    {
      Text(QuestionIds.ThreePlPartnerName, "Acme Logistics"),
      Text(QuestionIds.ThreePlPartnerId, TestOrders.PartnerId),
      ChoiceByText("Can your system exchange GS1", "yes"),
      Choice(QuestionIds.ThreePlEnvironments, "sandbox")
    };

    if (!pushWithOAuth)
    {
      answers.Add(ChoiceByText("How should Arla send messages", "pull"));
      return answers;
    }

    answers.AddRange(
    [
      ChoiceByText("How should Arla send messages", "push"),
      Text(QuestionIds.ThreePlWarehouseOutboundUrl, "https://partner.example.com/outbound"),
      Text(QuestionIds.ThreePlDespatchAdviceUrl, "https://partner.example.com/despatch"),
      ChoiceByText("Do you want to receive Item Data", "no"),
      ChoiceByText("Do you want to receive Order Messages", "no"),
      Choice(QuestionIds.ThreePlAuthentication, "oauth2"),
      Choice(QuestionIds.ThreePlOAuthFlow, "client_credentials"),
      Text(QuestionIds.ThreePlTokenUrl, "https://login.partner.example.com/token"),
      Text(QuestionIds.ThreePlClientId, "client-123")
    ]);
    return answers;
  }
}

/// <summary>Orders for the database: like <see cref="TestOrders"/>, but they point at the seeded 3PL type by id only.</summary>
public static class DbOrders
{
  public static Order New(
    OrderStatus status = OrderStatus.InProgress,
    StepStatus[]? steps = null,
    DateTimeOffset? updatedAt = null,
    string requestedBy = TestOrders.RequestedBy,
    DateTimeOffset? createdAt = null)
  {
    // Postgres keeps microseconds, so times are rounded to whole seconds to compare equal after a round trip.
    var stepTime = Truncate(updatedAt ?? DateTimeOffset.UtcNow);
    var statuses = steps ?? [StepStatus.InProgress, StepStatus.Received, StepStatus.Received];

    var order = new Order
    {
      IntegrationTypeId = IntegrationTypeIds.ThreePl,
      RequestedBy = requestedBy,
      PartnerName = "Acme Logistics",
      CreatedAt = Truncate(createdAt ?? TestOrders.CreatedAt),
      Status = status,
      Answers =
      {
        new OrderAnswer { QuestionId = QuestionIds.ThreePlPartnerName, QuestionText = "Company name?", Value = "Acme Logistics" },
        new OrderAnswer { QuestionId = QuestionIds.ThreePlPartnerId, QuestionText = "PartnerID?", Value = TestOrders.PartnerId }
      }
    };

    string[] names = [OrderStepCatalog.Apim, OrderStepCatalog.EntraId, OrderStepCatalog.KeyVault];
    for (var i = 0; i < names.Length; i++)
      order.Steps.Add(new OrderStep
      {
        ServiceName = names[i], StepOrder = i + 1, Status = statuses[i], UpdatedAt = stepTime, Order = order
      });

    return order;
  }

  public static DateTimeOffset Truncate(DateTimeOffset time) =>
    new(time.UtcTicks - time.UtcTicks % TimeSpan.TicksPerSecond, TimeSpan.Zero);
}
