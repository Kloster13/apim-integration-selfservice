using Entities;
using Entities.Enums;
using Microsoft.EntityFrameworkCore;

namespace DatabaseRepositories.Data;

public static class DatabaseSeeder
{
  /// <summary>Adds the REST API and 3PL integration types if they are missing.</summary>
  /// <summary>Adds the REST API and 3PL integration types if they are missing.</summary>
  public static async Task SeedAsync(AppDbContext context, CancellationToken ct = default)
  {
    if (!await context.IntegrationTypes.AnyAsync(t => t.Id == SeedIds.RestApiType, ct))
      context.IntegrationTypes.Add(BuildRestApi());

    if (!await context.IntegrationTypes.AnyAsync(t => t.Id == SeedIds.ThreePlType, ct))
      context.IntegrationTypes.Add(BuildThreePl());

    await context.SaveChangesAsync(ct);
  }

  private static IntegrationType BuildRestApi()
  {
    var isPublic = new Question
    {
      Id = SeedIds.IsPublicQuestion,
      QuestionOrder = 1,
      Text = "Is the API public?",
      QuestionType = QuestionType.SingleChoice,
      IsRequired = true,
      IsStart = true
    };
    var apiName = new Question
    {
      Id = SeedIds.ApiNameQuestion,
      QuestionOrder = 2,
      Text = "Name for API?",
      QuestionType = QuestionType.TextInput,
      IsRequired = true
    };
    var reason = new Question
    {
      Id = SeedIds.ReasonQuestion,
      QuestionOrder = 3,
      Text = "How are you today?",
      QuestionType = QuestionType.TextInput,
      IsRequired = false
    };

    var yes = new AnswerOption { Id = SeedIds.YesOption, Label = "Yes", Value = "yes" };
    var no = new AnswerOption { Id = SeedIds.NoOption, Label = "No", Value = "no" };
    isPublic.AnswerOptions.Add(yes);
    isPublic.AnswerOptions.Add(no);

    isPublic.OutgoingTransitions.Add(new Transition { Id = SeedIds.IsPublicYesTransition, WhenOption = yes, ToQuestion = apiName });
    isPublic.OutgoingTransitions.Add(new Transition { Id = SeedIds.IsPublicNoTransition, WhenOption = no, ToQuestion = reason });
    reason.OutgoingTransitions.Add(new Transition { Id = SeedIds.ReasonDefaultTransition, ToQuestion = apiName });
    apiName.OutgoingTransitions.Add(new Transition { Id = SeedIds.ApiNameDefaultTransition, ToQuestion = null });

    return new IntegrationType
    {
      Id = SeedIds.RestApiType,
      Name = "REST API",
      Description = "Expose a REST API via APIM",
      Questions = { isPublic, apiName, reason }
    };
  }

  /// <summary>
  /// 3PL question flow (Q1-Q15, plus the PartnerID question right after Q1). All questions are required and asked once for all selected environments.
  /// URL questions are TextInput with TextFormat.Url; AnswerValidator requires an https URL for them.
  /// </summary>
  private static IntegrationType BuildThreePl()
  {
    static Question Q(Guid id, int order, string text, QuestionType type, bool isStart = false,
      TextFormat format = TextFormat.None) => new()
    {
      Id = id,
      QuestionOrder = order,
      Text = text,
      QuestionType = type,
      IsRequired = true,
      IsStart = isStart,
      TextFormat = format
    };

    static AnswerOption Opt(Question question, Guid id, string label, string value)
    {
      var option = new AnswerOption { Id = id, Label = label, Value = value };
      question.AnswerOptions.Add(option);
      return option;
    }

    // From the question, the default transition (no answer option). to = null ends the flow.
    static void Default(Question from, Guid id, Question? to) =>
      from.OutgoingTransitions.Add(new Transition { Id = id, ToQuestion = to });

    // From the question, the transition taken when the given answer option is chosen.
    static void When(Question from, Guid id, AnswerOption option, Question? to) =>
      from.OutgoingTransitions.Add(new Transition { Id = id, WhenOption = option, ToQuestion = to });

    var q1 = Q(SeedIds.ThreePlQ1, 1, "What is the name of your company?", QuestionType.TextInput, isStart: true);
    var qPartnerId = Q(SeedIds.ThreePlPartnerId, 2,
      "What is the SAP plant number (PartnerID)? It must be provided by the SAP team, for example W381_3PL.",
      QuestionType.TextInput);
    var q2 = Q(SeedIds.ThreePlQ2, 3, "Can your system exchange GS1 messages over REST and use OAuth 2.0?", QuestionType.SingleChoice);
    var q3 = Q(SeedIds.ThreePlQ3, 4, "Which environments should be set up?", QuestionType.MultipleChoice);
    var q4 = Q(SeedIds.ThreePlQ4, 5, "How should Arla send messages to you?", QuestionType.SingleChoice);
    var q5 = Q(SeedIds.ThreePlQ5, 6, "What is the endpoint for Warehouse Outbound Instructions?", QuestionType.TextInput,
      format: TextFormat.Url);
    var q6 = Q(SeedIds.ThreePlQ6, 7, "What is the endpoint for Despatch Advice?", QuestionType.TextInput,
      format: TextFormat.Url);
    var q7 = Q(SeedIds.ThreePlQ7, 8, "Do you want to receive Item Data Notifications?", QuestionType.SingleChoice);
    var q8 = Q(SeedIds.ThreePlQ8, 9, "What is the endpoint for Item Data Notifications?", QuestionType.TextInput,
      format: TextFormat.Url);
    var q9 = Q(SeedIds.ThreePlQ9, 10, "Do you want to receive Order Messages?", QuestionType.SingleChoice);
    var q10 = Q(SeedIds.ThreePlQ10, 11, "What is the endpoint for Order Messages?", QuestionType.TextInput,
      format: TextFormat.Url);
    var q11 = Q(SeedIds.ThreePlQ11, 12, "How should Arla authenticate when calling your endpoints?", QuestionType.SingleChoice);
    var q12 = Q(SeedIds.ThreePlQ12, 13, "Which OAuth flow do you use?", QuestionType.SingleChoice);
    var q13 = Q(SeedIds.ThreePlQ13, 14, "What is your token URL?", QuestionType.TextInput,
      format: TextFormat.Url);
    var q14 = Q(SeedIds.ThreePlQ14, 15, "What is your OAuth client ID?", QuestionType.TextInput);
    var q15 = Q(SeedIds.ThreePlQ15, 16, "What is the name of the API key header?", QuestionType.TextInput);

    // Answer options
    Opt(q2, SeedIds.ThreePlQ2Yes, "Yes", "yes");
    Opt(q2, SeedIds.ThreePlQ2No, "No", "no");

    Opt(q3, SeedIds.ThreePlQ3Sandbox, "Sandbox", "sandbox");

    var q4Push = Opt(q4, SeedIds.ThreePlQ4Push, "Push (Arla sends to your endpoint)", "push");
    var q4Pull = Opt(q4, SeedIds.ThreePlQ4Pull, "Pull (you fetch from Service Bus)", "pull");

    var q7Yes = Opt(q7, SeedIds.ThreePlQ7Yes, "Yes", "yes");
    var q7No = Opt(q7, SeedIds.ThreePlQ7No, "No", "no");

    var q9Yes = Opt(q9, SeedIds.ThreePlQ9Yes, "Yes", "yes");
    var q9No = Opt(q9, SeedIds.ThreePlQ9No, "No", "no");

    var q11OAuth = Opt(q11, SeedIds.ThreePlQ11OAuth, "OAuth 2.0", "oauth2");
    var q11Basic = Opt(q11, SeedIds.ThreePlQ11Basic, "Basic authentication", "basic");
    var q11ApiKey = Opt(q11, SeedIds.ThreePlQ11ApiKey, "API key", "api_key");

    Opt(q12, SeedIds.ThreePlQ12ClientCredentials, "Client credentials", "client_credentials");
    Opt(q12, SeedIds.ThreePlQ12Ropc, "ROPC", "ropc");

    // Transitions
    Default(q1, SeedIds.ThreePlQ1Default, qPartnerId);
    Default(qPartnerId, SeedIds.ThreePlPartnerIdDefault, q2);
    Default(q2, SeedIds.ThreePlQ2Default, q3);
    Default(q3, SeedIds.ThreePlQ3Default, q4);
    When(q4, SeedIds.ThreePlQ4PushTransition, q4Push, q5);
    When(q4, SeedIds.ThreePlQ4PullTransition, q4Pull, null);
    Default(q5, SeedIds.ThreePlQ5Default, q6);
    Default(q6, SeedIds.ThreePlQ6Default, q7);
    When(q7, SeedIds.ThreePlQ7YesTransition, q7Yes, q8);
    When(q7, SeedIds.ThreePlQ7NoTransition, q7No, q9);
    Default(q8, SeedIds.ThreePlQ8Default, q9);
    When(q9, SeedIds.ThreePlQ9YesTransition, q9Yes, q10);
    When(q9, SeedIds.ThreePlQ9NoTransition, q9No, q11);
    Default(q10, SeedIds.ThreePlQ10Default, q11);
    When(q11, SeedIds.ThreePlQ11OAuthTransition, q11OAuth, q12);
    When(q11, SeedIds.ThreePlQ11BasicTransition, q11Basic, null);
    When(q11, SeedIds.ThreePlQ11ApiKeyTransition, q11ApiKey, q15);
    Default(q12, SeedIds.ThreePlQ12Default, q13);
    Default(q13, SeedIds.ThreePlQ13Default, q14);
    Default(q14, SeedIds.ThreePlQ14Default, null);
    Default(q15, SeedIds.ThreePlQ15Default, null);

    return new IntegrationType
    {
      Id = SeedIds.ThreePlType,
      Name = "3PL",
      Description = "Onboard a 3PL partner (GS1 messages over REST with OAuth 2.0)",
      Questions = { q1, qPartnerId, q2, q3, q4, q5, q6, q7, q8, q9, q10, q11, q12, q13, q14, q15 }
    };
  }
}

internal static class SeedIds
{
  public static readonly Guid RestApiType = Guid.Parse("11111111-0000-0000-0000-000000000001");

  public static readonly Guid IsPublicQuestion = Guid.Parse("22222222-0000-0000-0000-000000000001");
  public static readonly Guid ApiNameQuestion = Guid.Parse("22222222-0000-0000-0000-000000000002");
  public static readonly Guid ReasonQuestion = Guid.Parse("22222222-0000-0000-0000-000000000003");

  public static readonly Guid YesOption = Guid.Parse("33333333-0000-0000-0000-000000000001");
  public static readonly Guid NoOption = Guid.Parse("33333333-0000-0000-0000-000000000002");

  public static readonly Guid IsPublicYesTransition = Guid.Parse("44444444-0000-0000-0000-000000000001");
  public static readonly Guid IsPublicNoTransition = Guid.Parse("44444444-0000-0000-0000-000000000002");
  public static readonly Guid ReasonDefaultTransition = Guid.Parse("44444444-0000-0000-0000-000000000003");
  public static readonly Guid ApiNameDefaultTransition = Guid.Parse("44444444-0000-0000-0000-000000000004");

  // ---- 3PL integration type ----
  /// <summary>Integration type "3PL".</summary>
  public static readonly Guid ThreePlType = IntegrationTypeIds.ThreePl;

  // 3PL questions
  /// <summary>Q1: What is the name of your company? (start question)</summary>
  public static readonly Guid ThreePlQ1 = QuestionIds.ThreePlPartnerName;
  /// <summary>Q2: Can your system exchange GS1 messages over REST and use OAuth 2.0?</summary>
  public static readonly Guid ThreePlQ2 = Guid.Parse("55555555-0000-0000-0000-000000000002");
  /// <summary>Q3: Which environments should be set up?</summary>
  public static readonly Guid ThreePlQ3 = QuestionIds.ThreePlEnvironments;
  /// <summary>Q4: How should Arla send messages to you? (Push/Pull)</summary>
  public static readonly Guid ThreePlQ4 = Guid.Parse("55555555-0000-0000-0000-000000000004");
  /// <summary>Q5: Endpoint for Warehouse Outbound Instructions.</summary>
  public static readonly Guid ThreePlQ5 = QuestionIds.ThreePlWarehouseOutboundUrl;
  /// <summary>Q6: Endpoint for Despatch Advice.</summary>
  public static readonly Guid ThreePlQ6 = QuestionIds.ThreePlDespatchAdviceUrl;
  /// <summary>Q7: Do you want to receive Item Data Notifications?</summary>
  public static readonly Guid ThreePlQ7 = Guid.Parse("55555555-0000-0000-0000-000000000007");
  /// <summary>Q8: Endpoint for Item Data Notifications.</summary>
  public static readonly Guid ThreePlQ8 = QuestionIds.ThreePlItemDataUrl;
  /// <summary>Q9: Do you want to receive Order Messages?</summary>
  public static readonly Guid ThreePlQ9 = Guid.Parse("55555555-0000-0000-0000-000000000009");
  /// <summary>Q10: Endpoint for Order Messages.</summary>
  public static readonly Guid ThreePlQ10 = QuestionIds.ThreePlOrderMessageUrl;
  /// <summary>Q11: How should Arla authenticate when calling your endpoints?</summary>
  public static readonly Guid ThreePlQ11 = QuestionIds.ThreePlAuthentication;
  /// <summary>Q12: Which OAuth flow do you use?</summary>
  public static readonly Guid ThreePlQ12 = QuestionIds.ThreePlOAuthFlow;
  /// <summary>Q13: What is your token URL?</summary>
  public static readonly Guid ThreePlQ13 = QuestionIds.ThreePlTokenUrl;
  /// <summary>Q14: What is your OAuth client ID?</summary>
  public static readonly Guid ThreePlQ14 = QuestionIds.ThreePlClientId;
  /// <summary>Q15: What is the name of the API key header?</summary>
  public static readonly Guid ThreePlQ15 = QuestionIds.ThreePlApiKeyHeader;
  /// <summary>PartnerID: the SAP plant number. Asked right after Q1.</summary>
  public static readonly Guid ThreePlPartnerId = QuestionIds.ThreePlPartnerId;

  // 3PL answer options
  /// <summary>Q2 answer: Yes.</summary>
  public static readonly Guid ThreePlQ2Yes = Guid.Parse("66666666-0000-0000-0000-000000000001");
  /// <summary>Q2 answer: No (rejected by validation in code).</summary>
  public static readonly Guid ThreePlQ2No = Guid.Parse("66666666-0000-0000-0000-000000000002");
  /// <summary>Q3 answer: Sandbox.</summary>
  public static readonly Guid ThreePlQ3Sandbox = Guid.Parse("66666666-0000-0000-0000-000000000003");
  /// <summary>Q4 answer: Push.</summary>
  public static readonly Guid ThreePlQ4Push = Guid.Parse("66666666-0000-0000-0000-000000000004");
  /// <summary>Q4 answer: Pull.</summary>
  public static readonly Guid ThreePlQ4Pull = Guid.Parse("66666666-0000-0000-0000-000000000005");
  /// <summary>Q7 answer: Yes.</summary>
  public static readonly Guid ThreePlQ7Yes = Guid.Parse("66666666-0000-0000-0000-000000000006");
  /// <summary>Q7 answer: No.</summary>
  public static readonly Guid ThreePlQ7No = Guid.Parse("66666666-0000-0000-0000-000000000007");
  /// <summary>Q9 answer: Yes.</summary>
  public static readonly Guid ThreePlQ9Yes = Guid.Parse("66666666-0000-0000-0000-000000000008");
  /// <summary>Q9 answer: No.</summary>
  public static readonly Guid ThreePlQ9No = Guid.Parse("66666666-0000-0000-0000-000000000009");
  /// <summary>Q11 answer: OAuth 2.0.</summary>
  public static readonly Guid ThreePlQ11OAuth = Guid.Parse("66666666-0000-0000-0000-000000000010");
  /// <summary>Q11 answer: Basic authentication.</summary>
  public static readonly Guid ThreePlQ11Basic = Guid.Parse("66666666-0000-0000-0000-000000000011");
  /// <summary>Q11 answer: API key.</summary>
  public static readonly Guid ThreePlQ11ApiKey = Guid.Parse("66666666-0000-0000-0000-000000000012");
  /// <summary>Q12 answer: Client credentials.</summary>
  public static readonly Guid ThreePlQ12ClientCredentials = Guid.Parse("66666666-0000-0000-0000-000000000013");
  /// <summary>Q12 answer: ROPC.</summary>
  public static readonly Guid ThreePlQ12Ropc = Guid.Parse("66666666-0000-0000-0000-000000000014");

  // 3PL transitions
  /// <summary>Q1 default -> Q2.</summary>
  public static readonly Guid ThreePlQ1Default = Guid.Parse("77777777-0000-0000-0000-000000000001");
  /// <summary>Q2 default -> Q3.</summary>
  public static readonly Guid ThreePlQ2Default = Guid.Parse("77777777-0000-0000-0000-000000000002");
  /// <summary>Q3 default -> Q4.</summary>
  public static readonly Guid ThreePlQ3Default = Guid.Parse("77777777-0000-0000-0000-000000000003");
  /// <summary>Q4 Push -> Q5.</summary>
  public static readonly Guid ThreePlQ4PushTransition = Guid.Parse("77777777-0000-0000-0000-000000000004");
  /// <summary>Q4 Pull -> End.</summary>
  public static readonly Guid ThreePlQ4PullTransition = Guid.Parse("77777777-0000-0000-0000-000000000005");
  /// <summary>Q5 default -> Q6.</summary>
  public static readonly Guid ThreePlQ5Default = Guid.Parse("77777777-0000-0000-0000-000000000006");
  /// <summary>Q6 default -> Q7.</summary>
  public static readonly Guid ThreePlQ6Default = Guid.Parse("77777777-0000-0000-0000-000000000007");
  /// <summary>Q7 Yes -> Q8.</summary>
  public static readonly Guid ThreePlQ7YesTransition = Guid.Parse("77777777-0000-0000-0000-000000000008");
  /// <summary>Q7 No -> Q9.</summary>
  public static readonly Guid ThreePlQ7NoTransition = Guid.Parse("77777777-0000-0000-0000-000000000009");
  /// <summary>Q8 default -> Q9.</summary>
  public static readonly Guid ThreePlQ8Default = Guid.Parse("77777777-0000-0000-0000-000000000010");
  /// <summary>Q9 Yes -> Q10.</summary>
  public static readonly Guid ThreePlQ9YesTransition = Guid.Parse("77777777-0000-0000-0000-000000000011");
  /// <summary>Q9 No -> Q11.</summary>
  public static readonly Guid ThreePlQ9NoTransition = Guid.Parse("77777777-0000-0000-0000-000000000012");
  /// <summary>Q10 default -> Q11.</summary>
  public static readonly Guid ThreePlQ10Default = Guid.Parse("77777777-0000-0000-0000-000000000013");
  /// <summary>Q11 OAuth 2.0 -> Q12.</summary>
  public static readonly Guid ThreePlQ11OAuthTransition = Guid.Parse("77777777-0000-0000-0000-000000000014");
  /// <summary>Q11 Basic authentication -> End.</summary>
  public static readonly Guid ThreePlQ11BasicTransition = Guid.Parse("77777777-0000-0000-0000-000000000015");
  /// <summary>Q11 API key -> Q15.</summary>
  public static readonly Guid ThreePlQ11ApiKeyTransition = Guid.Parse("77777777-0000-0000-0000-000000000016");
  /// <summary>Q12 default -> Q13.</summary>
  public static readonly Guid ThreePlQ12Default = Guid.Parse("77777777-0000-0000-0000-000000000017");
  /// <summary>Q13 default -> Q14.</summary>
  public static readonly Guid ThreePlQ13Default = Guid.Parse("77777777-0000-0000-0000-000000000018");
  /// <summary>Q14 default -> End.</summary>
  public static readonly Guid ThreePlQ14Default = Guid.Parse("77777777-0000-0000-0000-000000000019");
  /// <summary>Q15 default -> End.</summary>
  public static readonly Guid ThreePlQ15Default = Guid.Parse("77777777-0000-0000-0000-000000000020");
  /// <summary>PartnerID default -> Q2.</summary>
  public static readonly Guid ThreePlPartnerIdDefault = Guid.Parse("77777777-0000-0000-0000-000000000021");
}
