using Entities;

namespace Services;

/// <summary>
/// Turns the answers of a 3PL order into the tags on the partner's secret in Key Vault, following section 6 of
/// the question flow. SystemID is not here: it belongs to the environment and is added by the Key Vault worker.
/// </summary>
public static class PartnerTagMapper
{
  /// <summary>Value for a tag whose question was never asked on the path the partner took.</summary>
  public const string NotApplicable = "-";

  private const string AuthOAuth = "oauth2";
  private const string AuthBasic = "basic";

  private const string FlowClientCredentials = "client_credentials";
  private const string FlowRopc = "ropc";

  /// <summary>The Key Vault tags for the order's answers.</summary>
  /// <summary>The Key Vault tags for the order's answers.</summary>
  public static List<KeyValuePair<string, string>> Build(IEnumerable<OrderAnswer> answers)
  {
    var byQuestion = answers.ToDictionary(a => a.QuestionId, a => a.Value);

    string Text(Guid questionId) =>
      byQuestion.TryGetValue(questionId, out var value) && !string.IsNullOrWhiteSpace(value)
        ? value
        : NotApplicable;

    var tags = new List<KeyValuePair<string, string>>
    {
      new("PartnerID", Text(QuestionIds.ThreePlPartnerId))
    };

    // A partner that skips the authentication question gets N for both.
    byQuestion.TryGetValue(QuestionIds.ThreePlAuthentication, out var auth);
    tags.Add(new("SecurityModelOauth", auth == AuthOAuth ? OAuthModel(byQuestion) : "N"));
    tags.Add(new("BasicAuthorization", auth == AuthBasic ? "Y" : "N"));

    tags.Add(new("ClientID", Text(QuestionIds.ThreePlClientId)));
    tags.Add(new("OauthUrl", Text(QuestionIds.ThreePlTokenUrl)));
    tags.Add(new("DespatchAdviceMessage", Text(QuestionIds.ThreePlDespatchAdviceUrl)));
    tags.Add(new("WarehouseOutboundInstruction", Text(QuestionIds.ThreePlWarehouseOutboundUrl)));
    tags.Add(new("ItemDataNotification", Text(QuestionIds.ThreePlItemDataUrl)));
    tags.Add(new("OrderMessage", Text(QuestionIds.ThreePlOrderMessageUrl)));

    // Fixed values, not asked in the flow.
    tags.Add(new("SubscriptionNeeded", "N"));
    tags.Add(new("OldSecretID", NotApplicable));

    return tags;
  }

  /// <summary>The SAP plant number the partner was ordered with.</summary>
  public static string PartnerId(IEnumerable<OrderAnswer> answers) =>
    answers.SingleOrDefault(a => a.QuestionId == QuestionIds.ThreePlPartnerId)?.Value
    ?? throw new InvalidOperationException("The order has no PartnerID answer.");

  private static string OAuthModel(Dictionary<Guid, string> byQuestion) =>
    byQuestion.GetValueOrDefault(QuestionIds.ThreePlOAuthFlow) switch
    {
      FlowClientCredentials => "Y",
      FlowRopc => "ROPC",
      var other => throw new InvalidOperationException($"Unknown OAuth flow '{other}'.")
    };
}
