using Entities;
using Services;

namespace PortalBackend.Tests.UnitTests;

public class PartnerTagMapperTests
{
  private static OrderAnswer Answer(Guid questionId, string value) =>
    new() { QuestionId = questionId, QuestionText = "q", Value = value };

  private static List<OrderAnswer> Answers(params (Guid Question, string Value)[] answers) =>
    [Answer(QuestionIds.ThreePlPartnerId, "PL02_3PL"), ..answers.Select(a => Answer(a.Question, a.Value))];

  private static string Tag(List<KeyValuePair<string, string>> tags, string key) =>
    Assert.Single(tags, t => t.Key == key).Value;

  // ---------- security model ----------

  [Fact]
  public void OAuthWithClientCredentials_IsSecurityModelY()
  {
    var tags = PartnerTagMapper.Build(Answers(
      (QuestionIds.ThreePlAuthentication, "oauth2"), (QuestionIds.ThreePlOAuthFlow, "client_credentials")));

    Assert.Equal("Y", Tag(tags, "SecurityModelOauth"));
    Assert.Equal("N", Tag(tags, "BasicAuthorization"));
  }

  [Fact]
  public void OAuthWithRopc_IsSecurityModelRopc()
  {
    var tags = PartnerTagMapper.Build(Answers(
      (QuestionIds.ThreePlAuthentication, "oauth2"), (QuestionIds.ThreePlOAuthFlow, "ropc")));

    Assert.Equal("ROPC", Tag(tags, "SecurityModelOauth"));
  }

  [Fact]
  public void OAuthWithUnknownFlow_IsAnError()
  {
    Assert.Throws<InvalidOperationException>(() => PartnerTagMapper.Build(Answers(
      (QuestionIds.ThreePlAuthentication, "oauth2"), (QuestionIds.ThreePlOAuthFlow, "implicit"))));
  }

  [Fact]
  public void BasicAuthentication_IsBasicAuthorizationY()
  {
    var tags = PartnerTagMapper.Build(Answers((QuestionIds.ThreePlAuthentication, "basic")));

    Assert.Equal("N", Tag(tags, "SecurityModelOauth"));
    Assert.Equal("Y", Tag(tags, "BasicAuthorization"));
  }

  [Fact]
  public void PullPartnerWithoutAuthenticationQuestion_IsNForBoth()
  {
    var tags = PartnerTagMapper.Build(Answers());

    Assert.Equal("N", Tag(tags, "SecurityModelOauth"));
    Assert.Equal("N", Tag(tags, "BasicAuthorization"));
  }

  // ---------- values from the answers ----------

  [Fact]
  public void AnsweredQuestions_BecomeTheirTags()
  {
    var tags = PartnerTagMapper.Build(Answers(
      (QuestionIds.ThreePlAuthentication, "oauth2"),
      (QuestionIds.ThreePlOAuthFlow, "client_credentials"),
      (QuestionIds.ThreePlClientId, "client-123"),
      (QuestionIds.ThreePlTokenUrl, "https://login.example.com/token"),
      (QuestionIds.ThreePlDespatchAdviceUrl, "https://p.example.com/despatch"),
      (QuestionIds.ThreePlWarehouseOutboundUrl, "https://p.example.com/outbound"),
      (QuestionIds.ThreePlItemDataUrl, "https://p.example.com/items"),
      (QuestionIds.ThreePlOrderMessageUrl, "https://p.example.com/orders")));

    Assert.Equal("PL02_3PL", Tag(tags, "PartnerID"));
    Assert.Equal("client-123", Tag(tags, "ClientID"));
    Assert.Equal("https://login.example.com/token", Tag(tags, "OauthUrl"));
    Assert.Equal("https://p.example.com/despatch", Tag(tags, "DespatchAdviceMessage"));
    Assert.Equal("https://p.example.com/outbound", Tag(tags, "WarehouseOutboundInstruction"));
    Assert.Equal("https://p.example.com/items", Tag(tags, "ItemDataNotification"));
    Assert.Equal("https://p.example.com/orders", Tag(tags, "OrderMessage"));
  }

  [Fact]
  public void QuestionsNotAsked_AreNotApplicable()
  {
    var tags = PartnerTagMapper.Build(Answers());

    foreach (var key in new[] { "ClientID", "OauthUrl", "DespatchAdviceMessage", "WarehouseOutboundInstruction",
               "ItemDataNotification", "OrderMessage" })
      Assert.Equal(PartnerTagMapper.NotApplicable, Tag(tags, key));
  }

  [Fact]
  public void BlankAnswer_IsNotApplicable()
  {
    var tags = PartnerTagMapper.Build(Answers((QuestionIds.ThreePlClientId, "  ")));

    Assert.Equal(PartnerTagMapper.NotApplicable, Tag(tags, "ClientID"));
  }

  [Fact]
  public void FixedTags_AreAlwaysSet()
  {
    var tags = PartnerTagMapper.Build(Answers());

    Assert.Equal("N", Tag(tags, "SubscriptionNeeded"));
    Assert.Equal(PartnerTagMapper.NotApplicable, Tag(tags, "OldSecretID"));
    Assert.DoesNotContain(tags, t => t.Key is "SystemID" or "GLNLookup");
  }

  // ---------- PartnerID ----------

  [Fact]
  public void PartnerId_IsReadFromItsAnswer()
  {
    Assert.Equal("PL02_3PL", PartnerTagMapper.PartnerId(Answers()));
  }

  [Fact]
  public void PartnerId_Missing_IsAnError()
  {
    Assert.Throws<InvalidOperationException>(() =>
      PartnerTagMapper.PartnerId([Answer(QuestionIds.ThreePlPartnerName, "Acme")]));
  }
}
