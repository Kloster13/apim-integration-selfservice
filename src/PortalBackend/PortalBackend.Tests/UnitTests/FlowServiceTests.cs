using Contracts.Exceptions;
using Contracts.RepositoryContracts;
using Entities;
using Messaging.Dtos;
using Moq;
using PortalBackend.Tests.TestData;
using Services;
using Services.Dtos;
using static PortalBackend.Tests.TestData.TestFlows;

namespace PortalBackend.Tests.UnitTests;

public class FlowServiceTests
{
  private readonly Mock<IIntegrationTypeRepository> integrationRepo = new();
  private readonly Mock<IOrderRepository> orderRepo = new();
  private IntegrationType type = ThreePl();

  public FlowServiceTests()
  {
    integrationRepo.Setup(r => r.GetByIdWithQuestionsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
      .ReturnsAsync(() => type);
    integrationRepo.Setup(r => r.GetWithStartQuestionAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
      .ReturnsAsync(() => type);
  }

  private FlowService CreateService() => new(integrationRepo.Object, orderRepo.Object);

  private Task<FlowStateDto> Next(params QuestionAnswerDto[] answers) =>
    CreateService().GetNextQuestionAsync(new NextQuestionRequest(type.Id, TestOrders.RequestedBy, answers));

  private Task<CompletedFlow> Validate(IReadOnlyList<QuestionAnswerDto> answers) =>
    CreateService().ValidateCompletedFlowAsync(type.Id, answers);

  private async Task<FlowValidationException> AssertInvalid(Guid expectedQuestionId, params QuestionAnswerDto[] answers)
  {
    var error = await Assert.ThrowsAsync<FlowValidationException>(() => Next(answers));
    Assert.Equal(expectedQuestionId, error.QuestionId);
    return error;
  }

  // ---------- walking the flow ----------

  [Fact]
  public async Task FirstQuestion_ReturnsTheTypeWithItsQuestionsInOrder()
  {
    var dto = await CreateService().GetFirstQuestionAsync(type.Id);

    Assert.NotNull(dto);
    Assert.Equal(TypeName, dto.Name);
    Assert.Equal(QuestionIds.ThreePlPartnerName, dto.Questions[0].Id);
    Assert.True(dto.Questions[0].IsStart);
  }

  [Fact]
  public async Task FirstQuestion_UnknownType_IsNotFound()
  {
    integrationRepo.Setup(r => r.GetWithStartQuestionAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
      .ReturnsAsync((IntegrationType?)null);

    await Assert.ThrowsAsync<NotFoundException>(() => CreateService().GetFirstQuestionAsync(Guid.NewGuid()));
  }

  [Fact]
  public async Task NoAnswers_NextIsTheStartQuestion()
  {
    var state = await Next();

    Assert.Equal(QuestionIds.ThreePlPartnerName, state.NextQuestion?.Id);
    Assert.False(state.IsComplete);
    Assert.Empty(state.Answers);
  }

  [Fact]
  public async Task OneAnswer_NextIsTheFollowingQuestion()
  {
    var state = await Next(Text(QuestionIds.ThreePlPartnerName, "Acme"));

    Assert.Equal(QuestionIds.ThreePlPartnerId, state.NextQuestion?.Id);
    Assert.Single(state.Answers);
  }

  [Fact]
  public async Task AllAnswers_FlowIsComplete()
  {
    var state = await Next(CompleteAnswers().ToArray());

    Assert.Null(state.NextQuestion);
    Assert.True(state.IsComplete);
  }

  [Fact]
  public async Task UnknownType_IsNotFound()
  {
    integrationRepo.Setup(r => r.GetByIdWithQuestionsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
      .ReturnsAsync((IntegrationType?)null);

    await Assert.ThrowsAsync<NotFoundException>(() => Next());
  }

  // ---------- branching ----------

  [Fact]
  public async Task SelectedOption_FollowsItsOwnTransition()
  {
    var answers = CompleteAnswers().Where(a => a.QuestionId != DirectionQuestion).ToList();
    answers.Add(Choice(DirectionQuestion, DirPush));

    var state = await Next(answers.ToArray());

    Assert.Equal(EndpointUrlQuestion, state.NextQuestion?.Id);
  }

  [Fact]
  public async Task OptionWithoutOwnTransition_FollowsTheDefaultTransition()
  {
    var state = await Next(CompleteAnswers(push: false).ToArray());

    Assert.True(state.IsComplete);
  }

  [Fact]
  public async Task AnswerOnTheOtherBranch_IsRejected()
  {
    var answers = CompleteAnswers(push: false);
    answers.Add(Text(EndpointUrlQuestion, "https://partner.example.com"));

    await AssertInvalid(EndpointUrlQuestion, answers.ToArray());
  }

  // ---------- invalid answers ----------

  [Fact]
  public async Task AnswerToAQuestionOutsideTheType_IsRejected()
  {
    var foreign = Guid.NewGuid();

    await AssertInvalid(foreign, Text(foreign, "x"));
  }

  [Fact]
  public async Task AnswerAfterAnUnansweredQuestion_IsRejected()
  {
    // PartnerId is skipped, so the environments answer is not on the path yet.
    await AssertInvalid(QuestionIds.ThreePlEnvironments,
      Text(QuestionIds.ThreePlPartnerName, "Acme"),
      Choice(QuestionIds.ThreePlEnvironments, EnvSandbox));
  }

  [Theory]
  [InlineData("")]
  [InlineData("   ")]
  public async Task EmptyText_IsRejected(string value)
  {
    await AssertInvalid(QuestionIds.ThreePlPartnerName, Text(QuestionIds.ThreePlPartnerName, value));
  }

  [Fact]
  public async Task TwoTextValuesForOneQuestion_AreRejected()
  {
    await AssertInvalid(QuestionIds.ThreePlPartnerName,
      Text(QuestionIds.ThreePlPartnerName, "Acme"), Text(QuestionIds.ThreePlPartnerName, "Other"));
  }

  [Fact]
  public async Task OptionIdOnATextQuestion_IsRejected()
  {
    await AssertInvalid(QuestionIds.ThreePlPartnerName, Choice(QuestionIds.ThreePlPartnerName, EnvSandbox));
  }

  [Theory]
  [InlineData("http://partner.example.com")]
  [InlineData("partner.example.com")]
  [InlineData("ftp://partner.example.com")]
  public async Task UrlWithoutHttps_IsRejected(string url)
  {
    var answers = CompleteAnswers(push: true).Where(a => a.QuestionId != EndpointUrlQuestion).ToList();
    answers.Add(Text(EndpointUrlQuestion, url));

    var error = await AssertInvalid(EndpointUrlQuestion, answers.ToArray());
    Assert.Contains("https://", error.Message);
  }

  [Fact]
  public async Task OptionOfAnotherQuestion_IsRejected()
  {
    var answers = CompleteAnswers().Where(a => a.QuestionId != DirectionQuestion).ToList();
    answers.Add(Choice(DirectionQuestion, EnvSandbox));

    await AssertInvalid(DirectionQuestion, answers.ToArray());
  }

  [Fact]
  public async Task ChoiceWithoutOptionId_IsRejected()
  {
    var answers = CompleteAnswers().Where(a => a.QuestionId != DirectionQuestion).ToList();
    answers.Add(Text(DirectionQuestion, "push"));

    await AssertInvalid(DirectionQuestion, answers.ToArray());
  }

  [Fact]
  public async Task TwoAnswersToASingleChoice_AreRejected()
  {
    var answers = CompleteAnswers();
    answers.Add(Choice(DirectionQuestion, DirPush));

    await AssertInvalid(DirectionQuestion, answers.ToArray());
  }

  [Fact]
  public async Task SameOptionTwiceInAMultipleChoice_IsRejected()
  {
    await AssertInvalid(QuestionIds.ThreePlEnvironments,
      CompleteAnswers(environments: [EnvSandbox, EnvSandbox]).ToArray());
  }

  [Fact]
  public async Task FlowWithACycle_IsRejected()
  {
    type = Cycle(out var first, out var second);

    await AssertInvalid(first, Text(first, "a"), Text(second, "b"));
  }

  [Fact]
  public async Task TypeWithoutStartQuestion_IsRejected()
  {
    foreach (var question in type.Questions)
      question.IsStart = false;

    await Assert.ThrowsAsync<FlowValidationException>(() => Next());
  }

  // ---------- validated answers ----------

  [Fact]
  public async Task CompleteFlow_TrimsTextAndJoinsMultipleChoice()
  {
    var flow = await Validate(CompleteAnswers(partnerName: "  Acme  ", environments: [EnvSandbox, EnvQa]));

    Assert.Equal("Acme", flow.Answers.Single(a => a.QuestionId == QuestionIds.ThreePlPartnerName).Value);
    Assert.Equal("sandbox, qa", flow.Answers.Single(a => a.QuestionId == QuestionIds.ThreePlEnvironments).Value);
    Assert.Equal("Company name?", flow.Answers[0].QuestionText);
    Assert.Same(type, flow.Type);
  }

  [Fact]
  public async Task IncompleteFlow_FailsOnTheNextQuestion()
  {
    var error = await Assert.ThrowsAsync<FlowValidationException>(() =>
      Validate([Text(QuestionIds.ThreePlPartnerName, "Acme")]));

    Assert.Equal(QuestionIds.ThreePlPartnerId, error.QuestionId);
  }

  // ---------- partner name ----------

  [Fact]
  public void PartnerName_IsReadFromItsAnswer()
  {
    var answers = new List<OrderAnswer>
    {
      new() { QuestionId = QuestionIds.ThreePlPartnerName, QuestionText = "q", Value = "Acme" }
    };

    Assert.Equal("Acme", CreateService().GetPartnerName(answers));
  }

  [Fact]
  public void PartnerName_LongerThan200Characters_IsRejected()
  {
    var answers = new List<OrderAnswer>
    {
      new() { QuestionId = QuestionIds.ThreePlPartnerName, QuestionText = "q", Value = new string('a', 201) }
    };

    var error = Assert.Throws<FlowValidationException>(() => CreateService().GetPartnerName(answers));
    Assert.Equal(QuestionIds.ThreePlPartnerName, error.QuestionId);
  }

  [Fact]
  public void PartnerName_Of200Characters_IsAccepted()
  {
    var answers = new List<OrderAnswer>
    {
      new() { QuestionId = QuestionIds.ThreePlPartnerName, QuestionText = "q", Value = new string('a', 200) }
    };

    Assert.Equal(200, CreateService().GetPartnerName(answers).Length);
  }

  // ---------- environments ----------

  private IReadOnlyList<ApimEnvironmentName> Environments(params Guid[] options)
  {
    var answers = CompleteAnswers(environments: options);
    return CreateService().GetEnvironments(new CompletedFlow(type, []), answers);
  }

  [Fact]
  public void Environments_AreMappedFromTheOptionValues()
  {
    Assert.Equal(
      [ApimEnvironmentName.SB, ApimEnvironmentName.DEV, ApimEnvironmentName.QA, ApimEnvironmentName.PROD],
      Environments(EnvSandbox, EnvDev, EnvQa, EnvProd));
  }

  [Fact]
  public void Environments_DuplicatesAreRemoved()
  {
    Assert.Equal([ApimEnvironmentName.SB], Environments(EnvSandbox, EnvSandbox));
  }

  [Fact]
  public void Environments_NoneChosen_IsRejected()
  {
    var answers = CompleteAnswers().Where(a => a.QuestionId != QuestionIds.ThreePlEnvironments).ToList();

    var error = Assert.Throws<FlowValidationException>(() =>
      CreateService().GetEnvironments(new CompletedFlow(type, []), answers));
    Assert.Equal(QuestionIds.ThreePlEnvironments, error.QuestionId);
  }

  [Fact]
  public void Environments_UnknownOptionValue_IsRejected()
  {
    type = ThreePl(withUnknownEnvironment: true);

    var error = Assert.Throws<FlowValidationException>(() => Environments(EnvUnknown));
    Assert.Equal(QuestionIds.ThreePlEnvironments, error.QuestionId);
  }

  [Fact]
  public void Environments_TypeWithoutEnvironmentsQuestion_IsAnError()
  {
    var withoutQuestion = Cycle(out _, out _);

    Assert.Throws<InvalidOperationException>(() =>
      CreateService().GetEnvironments(new CompletedFlow(withoutQuestion, []), CompleteAnswers()));
  }

  // ---------- partner config ----------

  [Fact]
  public async Task PartnerConfig_ComesFromTheOrderAnswers()
  {
    var order = TestOrders.ThreePl();
    orderRepo.Setup(r => r.GetWithAnswersAsync(order.Id, It.IsAny<CancellationToken>())).ReturnsAsync(order);

    var config = await CreateService().GetPartnerConfigAsync(order.Id);

    Assert.Equal(TestOrders.PartnerId, config.PartnerId);
    Assert.Contains(new KeyValuePair<string, string>("PartnerID", TestOrders.PartnerId), config.Tags);
  }

  [Fact]
  public async Task PartnerConfig_UnknownOrder_IsNotFound()
  {
    orderRepo.Setup(r => r.GetWithAnswersAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
      .ReturnsAsync((Order?)null);

    await Assert.ThrowsAsync<NotFoundException>(() => CreateService().GetPartnerConfigAsync(Guid.NewGuid()));
  }
}
