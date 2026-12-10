using System.Reflection;
using Contracts.RepositoryContracts;
using Entities;
using Messaging.Dtos;
using Microsoft.Extensions.DependencyInjection;
using PortalBackend.Tests.IntegrationTests.Infrastructure;
using Services;

namespace PortalBackend.Tests.IntegrationTests;

[Collection(DatabaseCollection.Name)]
[Trait("Category", "Integration")]
public class SeedDataTests(DatabaseFixture db) : DatabaseTest(db)
{
  [Fact]
  public async Task Seed_LoadsBothIntegrationTypes()
  {
    Assert.Equal(2, await Db.CountAsync("integration_type"));
    Assert.Equal(1, await Db.CountAsync("integration_type", $"id = '{IntegrationTypeIds.ThreePl}'"));
  }

  [Fact]
  public async Task Seed_RunTwice_AddsNothing()
  {
    var questions = await Db.CountAsync("question");
    var options = await Db.CountAsync("answer_option");
    var transitions = await Db.CountAsync("transition");

    await Db.SeedAsync();

    Assert.Equal(2, await Db.CountAsync("integration_type"));
    Assert.Equal(questions, await Db.CountAsync("question"));
    Assert.Equal(options, await Db.CountAsync("answer_option"));
    Assert.Equal(transitions, await Db.CountAsync("transition"));
  }

  public static TheoryData<string> QuestionIdNames() =>
    new(typeof(QuestionIds).GetFields(BindingFlags.Public | BindingFlags.Static).Select(f => f.Name));

  [Theory]
  [MemberData(nameof(QuestionIdNames))]
  public async Task EveryQuestionIdTheCodeUses_IsASeeded3PlQuestion(string name)
  {
    var id = (Guid)typeof(QuestionIds).GetField(name)!.GetValue(null)!;

    Assert.Equal(1, await Db.CountAsync("question",
      $"id = '{id}' AND integration_type_id = '{IntegrationTypeIds.ThreePl}'"));
  }

  [Fact]
  public async Task EveryOrderableType_IsSeeded()
  {
    foreach (var id in IntegrationTypeIds.Orderable)
      Assert.Equal(1, await Db.CountAsync("integration_type", $"id = '{id}'"));
  }

  [Fact]
  public async Task EveryQuestionButTheStart_CanBeReached()
  {
    var unreachable = await Db.CountAsync("question",
      $"NOT is_start AND id NOT IN (SELECT to_question_id FROM {Db.Table("transition")} WHERE to_question_id IS NOT NULL)");

    Assert.Equal(0, unreachable);
  }

  [Fact]
  public async Task EnvironmentOptions_AreAllKnownToTheCode()
  {
    // FlowService maps these values to APIM environments. An unknown value would fail every order that chooses it.
    var unknown = await Db.CountAsync("answer_option",
      $"question_id = '{QuestionIds.ThreePlEnvironments}' AND value NOT IN ('sandbox', 'dev', 'qa', 'prod')");

    Assert.Equal(0, unknown);
  }

  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  public async Task CompleteAnswers_AreAcceptedByTheSeededFlow(bool pushWithOAuth)
  {
    var answers = await ThreePlAnswersAsync(pushWithOAuth);
    await using var scope = Scope();
    var flowService = scope.ServiceProvider.GetRequiredService<FlowService>();

    var flow = await flowService.ValidateCompletedFlowAsync(IntegrationTypeIds.ThreePl, answers);

    Assert.Equal(answers.Count, flow.Answers.Count);
    Assert.Equal("Acme Logistics", flowService.GetPartnerName(flow.Answers));
    Assert.Equal([ApimEnvironmentName.SB], flowService.GetEnvironments(flow, answers));
  }

  [Fact]
  public async Task PushWithOAuth_GivesTheTagsFromTheAnswers()
  {
    var answers = await ThreePlAnswersAsync(pushWithOAuth: true);
    await using var scope = Scope();
    var flow = await scope.ServiceProvider.GetRequiredService<FlowService>()
      .ValidateCompletedFlowAsync(IntegrationTypeIds.ThreePl, answers);

    var tags = PartnerTagMapper.Build(flow.Answers).ToDictionary(t => t.Key, t => t.Value);

    Assert.Equal("PL02_3PL", tags["PartnerID"]);
    Assert.Equal("Y", tags["SecurityModelOauth"]);
    Assert.Equal("N", tags["BasicAuthorization"]);
    Assert.Equal("client-123", tags["ClientID"]);
    Assert.Equal("https://login.partner.example.com/token", tags["OauthUrl"]);
    Assert.Equal("https://partner.example.com/outbound", tags["WarehouseOutboundInstruction"]);
    Assert.Equal("https://partner.example.com/despatch", tags["DespatchAdviceMessage"]);
    Assert.Equal(PartnerTagMapper.NotApplicable, tags["ItemDataNotification"]);
  }

  [Fact]
  public async Task WalkingTheSeededFlow_EndsComplete()
  {
    var answers = await ThreePlAnswersAsync();
    await using var scope = Scope();
    var flowService = scope.ServiceProvider.GetRequiredService<FlowService>();
    var given = new List<Services.Dtos.QuestionAnswerDto>();

    var state = await flowService.GetNextQuestionAsync(new(IntegrationTypeIds.ThreePl, "user", given));
    while (state.NextQuestion is { } next)
    {
      given.AddRange(answers.Where(a => a.QuestionId == next.Id));
      Assert.Contains(given, a => a.QuestionId == next.Id); // the test answers cover every question on the path
      state = await flowService.GetNextQuestionAsync(new(IntegrationTypeIds.ThreePl, "user", given));
    }

    Assert.True(state.IsComplete);
  }
}
