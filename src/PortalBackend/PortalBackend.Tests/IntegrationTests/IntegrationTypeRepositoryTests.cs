using Contracts.RepositoryContracts;
using Entities;
using Entities.Enums;
using Microsoft.Extensions.DependencyInjection;
using PortalBackend.Tests.IntegrationTests.Infrastructure;

namespace PortalBackend.Tests.IntegrationTests;

[Collection(DatabaseCollection.Name)]
[Trait("Category", "Integration")]
public class IntegrationTypeRepositoryTests(DatabaseFixture db) : DatabaseTest(db)
{
  private async Task<T> Query<T>(Func<IIntegrationTypeRepository, Task<T>> query)
  {
    await using var scope = Scope();
    return await query(scope.ServiceProvider.GetRequiredService<IIntegrationTypeRepository>());
  }

  [Fact]
  public async Task GetAll_ReturnsEveryType()
  {
    var types = await Query(r => r.GetAllAsync());

    Assert.Equal(2, types.Count);
    Assert.Contains(types, t => t.Id == IntegrationTypeIds.ThreePl && t.Name == "3PL");
  }

  [Fact]
  public async Task GetById_ReturnsTheTypeWithoutQuestions()
  {
    var type = await Query(r => r.GetByIdAsync(IntegrationTypeIds.ThreePl));

    Assert.NotNull(type);
    Assert.Equal("3PL", type.Name);
    Assert.Empty(type.Questions);
  }

  [Fact]
  public async Task GetByIdWithQuestions_ReturnsQuestionsInOrderWithOptionsAndTransitions()
  {
    var type = await Query(r => r.GetByIdWithQuestionsAsync(IntegrationTypeIds.ThreePl));

    Assert.NotNull(type);
    Assert.Equal(16, type.Questions.Count);
    var orders = type.Questions.Select(q => q.QuestionOrder).ToList();
    Assert.Equal(orders.Order(), orders);

    var environments = type.Questions.Single(q => q.Id == QuestionIds.ThreePlEnvironments);
    Assert.Equal(QuestionType.MultipleChoice, environments.QuestionType);
    Assert.Contains(environments.AnswerOptions, o => o.Value == "sandbox");
    Assert.Single(environments.OutgoingTransitions);

    var authentication = type.Questions.Single(q => q.Id == QuestionIds.ThreePlAuthentication);
    Assert.Equal(3, authentication.AnswerOptions.Count);
    Assert.Equal(3, authentication.OutgoingTransitions.Count);
    Assert.All(authentication.OutgoingTransitions, t => Assert.NotNull(t.WhenOptionId));
  }

  [Fact]
  public async Task GetByIdWithQuestions_ReadsEnumsAndTextFormat()
  {
    var type = await Query(r => r.GetByIdWithQuestionsAsync(IntegrationTypeIds.ThreePl));

    Assert.Equal(TextFormat.Url, type!.Questions.Single(q => q.Id == QuestionIds.ThreePlTokenUrl).TextFormat);
    Assert.Equal(TextFormat.None, type.Questions.Single(q => q.Id == QuestionIds.ThreePlClientId).TextFormat);
    Assert.Equal(QuestionType.TextInput, type.Questions.Single(q => q.Id == QuestionIds.ThreePlClientId).QuestionType);
  }

  [Fact]
  public async Task GetWithStartQuestion_ReturnsOnlyTheStartQuestion()
  {
    var type = await Query(r => r.GetWithStartQuestionAsync(IntegrationTypeIds.ThreePl));

    var question = Assert.Single(type!.Questions);
    Assert.Equal(QuestionIds.ThreePlPartnerName, question.Id);
    Assert.True(question.IsStart);
  }

  [Fact]
  public async Task UnknownId_ReturnsNull()
  {
    var unknown = Guid.NewGuid();

    Assert.Null(await Query(r => r.GetByIdAsync(unknown)));
    Assert.Null(await Query(r => r.GetByIdWithQuestionsAsync(unknown)));
    Assert.Null(await Query(r => r.GetWithStartQuestionAsync(unknown)));
  }

  [Fact]
  public async Task QuestionRepository_ReturnsTheQuestionOrNull()
  {
    await using var scope = Scope();
    var repo = scope.ServiceProvider.GetRequiredService<IQuestionRepository>();

    var question = await repo.GetByIdAsync(QuestionIds.ThreePlPartnerId);

    Assert.NotNull(question);
    Assert.StartsWith("What is the SAP plant number", question.Text);
    Assert.Null(await repo.GetByIdAsync(Guid.NewGuid()));
  }
}
