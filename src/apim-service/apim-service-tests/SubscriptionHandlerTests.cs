using System.Net;
using System.Text.Json;
using apim_service;
using apim_service.Clients;
using Azure;
using Messaging;
using Messaging.Contracts;
using Messaging.Dtos;
using Messaging.Dtos.ServiceBusMessages;
using Messaging.Dtos.StepResults;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace apim_service_tests;

public class SubscriptionHandlerTests
{
  private const int MaxDeliveryCount = 5;
  private const string PrimaryKey = "primary-key-123";
  private const string SbVault = "https://kv-sb.vault.azure.net/";
  private const string QaVault = "https://kv-qa.vault.azure.net/";

  private static readonly DateTimeOffset CreatedAt = new(2025, 1, 6, 10, 21, 29, TimeSpan.FromHours(1));

  // When the order in Message() was placed: a little before the subscriptions in these tests are created.
  private static readonly DateTimeOffset OrderCreatedAt = CreatedAt.AddSeconds(-30);

  // A subscription with the same name that was there long before the order: it belongs to someone else.
  private static readonly CreatedSubscription SomeoneElses = new("3PL-AcmeLogistics", "Someone else's", "active",
    OrderCreatedAt.AddDays(-30), "/products/product-sb");

  private readonly Mock<IAzureManagementClient> azure = new();
  private readonly Mock<IKeyVaultClient> keyVault = new();
  private readonly Mock<IOrderMessagePublisher> publisher = new();

  private readonly List<(string EventType, OrderStepUpdated Payload)> published = [];
  private readonly List<(string Vault, string Name, string Value, IReadOnlyDictionary<string, string> Tags)> secrets = [];
  private readonly List<string> calls = [];

  // What Azure returns after a subscription is created. A test replaces it to change the answer.
  private Func<string, string, CreatedSubscription> created = (name, product) =>
    new CreatedSubscription(name, $"{name} display", "active", CreatedAt, $"/products/{product}");

  private readonly ApimOptions options = new()
  {
    MaxDeliveryCount = MaxDeliveryCount,
    Environments =
    {
      [ApimEnvironmentName.SB] = Environment("sb", SbVault),
      [ApimEnvironmentName.QA] = Environment("qa", QaVault)
    }
  };

  private static ApimEnvironment Environment(string key, string vault) => new()
  {
    AzureSubscriptionId = $"sub-{key}",
    ResourceGroupName = $"rg-{key}",
    ServiceName = $"apim-{key}",
    VaultURI = vault,
    Products = { ["3PL"] = $"product-{key}" }
  };

  public SubscriptionHandlerTests()
  {
    publisher
      .Setup(p => p.PublishAsync(It.IsAny<string>(), It.IsAny<OrderStepUpdated>(), It.IsAny<string?>(),
        It.IsAny<IDictionary<string, object>?>(), It.IsAny<CancellationToken>()))
      .Callback((string eventType, OrderStepUpdated payload, string? _, IDictionary<string, object>? _,
        CancellationToken _) => published.Add((eventType, payload)))
      .Returns(Task.CompletedTask);

    azure.Setup(a => a.GetSubscription(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
      .Returns((string _, string _, string service, string _) =>
      {
        calls.Add($"exists:{service}");
        return Task.FromResult<CreatedSubscription?>(null);
      });

    azure.Setup(a => a.CreateSubscription(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
        It.IsAny<string>(), It.IsAny<string>()))
      .Returns((string _, string _, string service, string product, string name) =>
      {
        calls.Add($"create:{service}");
        return Task.FromResult(created(name, product));
      });

    azure.Setup(a => a.GetPrimaryKey(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
      .Returns((string _, string _, string service, string _) =>
      {
        calls.Add($"key:{service}");
        return Task.FromResult(PrimaryKey);
      });

    azure.Setup(a => a.DeleteSubscription(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
      .Returns((string _, string _, string service, string _) =>
      {
        calls.Add($"delete:{service}");
        return Task.CompletedTask;
      });

    keyVault.Setup(k => k.SetSecretAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
        It.IsAny<IReadOnlyDictionary<string, string>>()))
      .Returns((string vault, string name, string value, IReadOnlyDictionary<string, string> tags) =>
      {
        calls.Add($"secret:{vault}");
        secrets.Add((vault, name, value, tags));
        return Task.FromResult("secret-id");
      });
  }

  private SubscriptionHandler CreateHandler() =>
    new(publisher.Object, azure.Object, keyVault.Object, Options.Create(options),
      NullLogger<SubscriptionHandler>.Instance);

  private static CreateSubscriptionMessage Message(
    ApimEnvironmentName[]? environments = null,
    string integrationName = "3PL",
    string partnerName = "Acme Logistics") =>
    new(Guid.NewGuid(), integrationName, partnerName, environments ?? [ApimEnvironmentName.SB], "user@example.com",
      OrderCreatedAt);

  private static ApimEnvironmentName[] BothEnvironments => [ApimEnvironmentName.SB, ApimEnvironmentName.QA];

  private OrderStepUpdated SinglePublished(string expectedEventType)
  {
    var (eventType, payload) = Assert.Single(published);
    Assert.Equal(expectedEventType, eventType);
    return payload;
  }

  private void SetupCreateThrows(string service, Exception exception) =>
    azure.Setup(a => a.CreateSubscription(It.IsAny<string>(), It.IsAny<string>(), service, It.IsAny<string>(),
        It.IsAny<string>()))
      .ThrowsAsync(exception);

  private void SetupGetKeyThrows(string service, Exception exception) =>
    azure.Setup(a => a.GetPrimaryKey(It.IsAny<string>(), It.IsAny<string>(), service, It.IsAny<string>()))
      .ThrowsAsync(exception);

  private void SetupSetSecretThrows(string vault, Exception exception) =>
    keyVault.Setup(k => k.SetSecretAsync(vault, It.IsAny<string>(), It.IsAny<string>(),
        It.IsAny<IReadOnlyDictionary<string, string>>()))
      .ThrowsAsync(exception);

  private void SetupDeleteThrows(string service, Exception exception) =>
    azure.Setup(a => a.DeleteSubscription(It.IsAny<string>(), It.IsAny<string>(), service, It.IsAny<string>()))
      .ThrowsAsync(exception);

  // ---------- happy path ----------

  [Fact]
  public async Task Success_CreatesTheSubscriptionInTheConfiguredServiceAndProduct()
  {
    await CreateHandler().HandleCreateSubscriptionAsync(Message(), 1, CancellationToken.None);

    azure.Verify(a => a.CreateSubscription("sub-sb", "rg-sb", "apim-sb", "product-sb", "3PL-AcmeLogistics"),
      Times.Once);
  }

  [Fact]
  public async Task Success_ChecksEveryEnvironmentBeforeCreatingAnything()
  {
    await CreateHandler().HandleCreateSubscriptionAsync(Message(BothEnvironments), 1, CancellationToken.None);

    Assert.Equal(
    [
      "exists:apim-sb", "exists:apim-qa",
      "create:apim-sb", "key:apim-sb", $"secret:{SbVault}",
      "create:apim-qa", "key:apim-qa", $"secret:{QaVault}"
    ], calls);
  }

  [Fact]
  public async Task Success_StoresThePrimaryKeyInTheVaultOfTheEnvironment()
  {
    await CreateHandler().HandleCreateSubscriptionAsync(Message(BothEnvironments), 1, CancellationToken.None);

    Assert.Collection(secrets,
      sb =>
      {
        Assert.Equal(SbVault, sb.Vault);
        Assert.Equal("3PL-AcmeLogistics-SB", sb.Name);
        Assert.Equal(PrimaryKey, sb.Value);
      },
      qa =>
      {
        Assert.Equal(QaVault, qa.Vault);
        Assert.Equal("3PL-AcmeLogistics-QA", qa.Name);
        Assert.Equal(PrimaryKey, qa.Value);
      });
  }

  [Fact]
  public async Task Success_PublishesStepCompletedWithOneResultPerEnvironment()
  {
    var message = Message(BothEnvironments);

    await CreateHandler().HandleCreateSubscriptionAsync(message, 1, CancellationToken.None);

    var update = SinglePublished(ServiceBusPublisher.EventTypes.StepCompleted);
    Assert.Equal(message.OrderId, update.OrderId);
    Assert.Equal(message.RequestedBy, update.RequestedBy);
    Assert.Equal("apim-service", update.ServiceName);
    Assert.True(update.Succeeded);
    Assert.Null(update.ErrorCode);
    Assert.Null(update.UserMessage);

    var result = update.Result!.Value.Deserialize<ApimStepResult>(new JsonSerializerOptions(JsonSerializerDefaults.Web));
    Assert.Collection(result!.Results,
      sb =>
      {
        Assert.Equal(ApimEnvironmentName.SB, sb.Environment);
        Assert.Equal("3PL-AcmeLogistics", sb.ApimSubscriptionName);
        Assert.Equal("3PL-AcmeLogistics display", sb.DisplayName);
        Assert.Equal("product-sb", sb.ApiProduct);
      },
      qa =>
      {
        Assert.Equal(ApimEnvironmentName.QA, qa.Environment);
        Assert.Equal("product-qa", qa.ApiProduct);
      });
  }

  [Fact]
  public async Task Success_UsesTheNameAzureReturnedInTheResult()
  {
    created = (_, product) => new CreatedSubscription("name-from-azure", "Shown name", "active", CreatedAt, $"/products/{product}");

    await CreateHandler().HandleCreateSubscriptionAsync(Message(), 1, CancellationToken.None);

    var update = SinglePublished(ServiceBusPublisher.EventTypes.StepCompleted);
    var result = update.Result!.Value.Deserialize<ApimStepResult>(new JsonSerializerOptions(JsonSerializerDefaults.Web));
    var entry = Assert.Single(result!.Results);
    Assert.Equal("name-from-azure", entry.ApimSubscriptionName);
    Assert.Equal("Shown name", entry.DisplayName);
  }

  [Fact]
  public async Task Success_NeverPutsTheKeyInTheResult()
  {
    await CreateHandler().HandleCreateSubscriptionAsync(Message(), 1, CancellationToken.None);

    var update = SinglePublished(ServiceBusPublisher.EventTypes.StepCompleted);
    Assert.DoesNotContain(PrimaryKey, update.Result!.Value.GetRawText());
  }

  [Fact]
  public async Task Success_ProductLookupIgnoresCase()
  {
    await CreateHandler().HandleCreateSubscriptionAsync(Message(integrationName: "3pl"), 1, CancellationToken.None);

    // The name keeps the case of the integration name; only the product lookup ignores it.
    azure.Verify(a => a.CreateSubscription("sub-sb", "rg-sb", "apim-sb", "product-sb", It.IsAny<string>()),
      Times.Once);
  }

  [Fact]
  public async Task Success_DoesNotRollBack()
  {
    await CreateHandler().HandleCreateSubscriptionAsync(Message(BothEnvironments), 1, CancellationToken.None);

    azure.Verify(a => a.DeleteSubscription(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
      It.IsAny<string>()), Times.Never);
  }

  // ---------- subscription name ----------

  [Theory]
  [InlineData("3PL", "Acme Logistics", "3PL-AcmeLogistics")]
  [InlineData("3PL", "acme logistics", "3PL-AcmeLogistics")]
  [InlineData("3PL", "AcmeLogistics", "3PL-AcmeLogistics")]
  [InlineData("3PL", "ACME", "3PL-ACME")]
  [InlineData("3PL", "  Acme   Co  ", "3PL-AcmeCo")]
  [InlineData("3PL", "Café Acme", "3PL-CafeAcme")]
  [InlineData("3PL", "Acme (DK) A/S", "3PL-AcmeDKAS")]
  [InlineData("3PL", "---Acme---", "3PL-Acme")]
  [InlineData("3PL", "Acme-Logistics 2", "3PL-AcmeLogistics2")]
  [InlineData("REST API", "Acme", "RESTAPI-Acme")]
  public async Task SubscriptionName_IsIntegrationHyphenPartnerNameInPascalCase(string integration, string partner,
    string expected)
  {
    options.Environments[ApimEnvironmentName.SB].Products[integration] = "any-product";

    await CreateHandler().HandleCreateSubscriptionAsync(Message(integrationName: integration, partnerName: partner), 1,
      CancellationToken.None);

    azure.Verify(a => a.GetSubscription("sub-sb", "rg-sb", "apim-sb", expected), Times.Once);
    azure.Verify(a => a.CreateSubscription("sub-sb", "rg-sb", "apim-sb", "any-product", expected), Times.Once);
  }

  [Fact]
  public async Task SubscriptionName_IsCutAtEightyCharacters()
  {
    await CreateHandler().HandleCreateSubscriptionAsync(Message(partnerName: new string('a', 100)), 1,
      CancellationToken.None);

    azure.Verify(a => a.CreateSubscription(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
      It.IsAny<string>(), It.Is<string>(n => n.Length == 80)), Times.Once);
  }

  [Theory]
  [InlineData("!!!")]
  [InlineData("   ")]
  [InlineData("---")]
  public async Task SubscriptionName_FailsWhenThePartnerNameHasNoUsableCharacters(string partner)
  {
    await CreateHandler().HandleCreateSubscriptionAsync(Message(partnerName: partner), 1, CancellationToken.None);

    var update = SinglePublished(ServiceBusPublisher.EventTypes.StepFailed);
    Assert.Equal(StepErrorCodes.InvalidPartnerName, update.ErrorCode);
    Assert.Equal(StepErrorMessages.InvalidPartnerName, update.UserMessage);
    Assert.Empty(calls);
  }

  // ---------- secret tags ----------

  private IReadOnlyDictionary<string, string> TagsOfTheSecret()
  {
    var secret = Assert.Single(secrets);
    return secret.Tags;
  }

  [Fact]
  public async Task SecretTags_MatchTheExistingApimSecrets()
  {
    await CreateHandler().HandleCreateSubscriptionAsync(Message(), 1, CancellationToken.None);

    var tags = TagsOfTheSecret();
    Assert.Equal("Y", tags["IsRelevant"]);
    Assert.Equal("365", tags["DaystoExpire"]);
    Assert.Equal("Active", tags["SubscriptionState"]);
    Assert.Equal("3PL-AcmeLogistics display", tags["DisplayName"]);
    Assert.Equal("product-sb", tags["ProductId"]);
    Assert.Equal("/products/product-sb", tags["Scope"]);
    Assert.Equal("01/06/2025 09:21:29", tags["SubscriptionCreatedDate"]);
    Assert.Equal(7, tags.Count);
  }

  [Fact]
  public async Task SecretTags_DoNotHaveAnOwner()
  {
    await CreateHandler().HandleCreateSubscriptionAsync(Message(), 1, CancellationToken.None);

    Assert.False(TagsOfTheSecret().ContainsKey("Owner"));
  }

  [Theory]
  [InlineData("active", "Active")]
  [InlineData("Active", "Active")]
  [InlineData("submitted", "Submitted")]
  [InlineData("suspended", "Suspended")]
  public async Task SecretTags_SubscriptionStateStartsWithACapital(string state, string expected)
  {
    created = (name, product) => new CreatedSubscription(name, "display", state, CreatedAt, "/products/x");

    await CreateHandler().HandleCreateSubscriptionAsync(Message(), 1, CancellationToken.None);

    Assert.Equal(expected, TagsOfTheSecret()["SubscriptionState"]);
  }

  [Fact]
  public async Task SecretTags_CreatedDateIsWrittenInUtcAsMonthDayYear()
  {
    // 23:30 at +02:00 is 21:30 UTC the same day. 00:30 at +02:00 is 22:30 UTC the day before.
    created = (name, _) => new CreatedSubscription(name, "display", "active",
      new DateTimeOffset(2025, 3, 1, 0, 30, 5, TimeSpan.FromHours(2)), "/products/x");

    await CreateHandler().HandleCreateSubscriptionAsync(Message(), 1, CancellationToken.None);

    Assert.Equal("02/28/2025 22:30:05", TagsOfTheSecret()["SubscriptionCreatedDate"]);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   ")]
  public async Task SecretTags_LeavesOutScopeWhenAzureGaveNone(string? scope)
  {
    created = (name, _) => new CreatedSubscription(name, "display", "active", CreatedAt, scope!);

    await CreateHandler().HandleCreateSubscriptionAsync(Message(), 1, CancellationToken.None);

    Assert.False(TagsOfTheSecret().ContainsKey("Scope"));
  }

  [Fact]
  public async Task SecretTags_LeavesOutCreatedDateWhenAzureGaveNone()
  {
    created = (name, _) => new CreatedSubscription(name, "display", "active", null, "/products/x");

    await CreateHandler().HandleCreateSubscriptionAsync(Message(), 1, CancellationToken.None);

    Assert.False(TagsOfTheSecret().ContainsKey("SubscriptionCreatedDate"));
  }

  // ---------- configuration ----------

  [Fact]
  public async Task UnconfiguredEnvironment_FailsTheStepBeforeAnythingIsCreated()
  {
    await CreateHandler().HandleCreateSubscriptionAsync(
      Message([ApimEnvironmentName.SB, ApimEnvironmentName.PROD]), 1, CancellationToken.None);

    var update = SinglePublished(ServiceBusPublisher.EventTypes.StepFailed);
    Assert.Equal(StepErrorCodes.ConfigMissing, update.ErrorCode);
    Assert.DoesNotContain("PROD", update.UserMessage);
    Assert.Equal(StepErrorMessages.ConfigMissing, update.UserMessage);
    Assert.Empty(calls);
  }

  [Theory]
  [InlineData("AzureSubscriptionId")]
  [InlineData("ServiceName")]
  [InlineData("ResourceGroupName")]
  [InlineData("VaultURI")]
  public async Task IncompleteEnvironment_IsTreatedAsNotConfigured(string missing)
  {
    var environment = options.Environments[ApimEnvironmentName.SB];
    switch (missing)
    {
      case "AzureSubscriptionId": environment.AzureSubscriptionId = ""; break;
      case "ServiceName": environment.ServiceName = ""; break;
      case "ResourceGroupName": environment.ResourceGroupName = " "; break;
      case "VaultURI": environment.VaultURI = "not a uri"; break;
    }

    await CreateHandler().HandleCreateSubscriptionAsync(Message(), 1, CancellationToken.None);

    var update = SinglePublished(ServiceBusPublisher.EventTypes.StepFailed);
    Assert.Equal(StepErrorCodes.ConfigMissing, update.ErrorCode);
    Assert.Empty(calls);
  }

  [Fact]
  public async Task MissingProduct_FailsTheStepWithoutNamingIntegrationOrEnvironment()
  {
    await CreateHandler().HandleCreateSubscriptionAsync(Message(integrationName: "REST API"), 1, CancellationToken.None);

    var update = SinglePublished(ServiceBusPublisher.EventTypes.StepFailed);
    Assert.Equal(StepErrorCodes.ConfigMissing, update.ErrorCode);
    Assert.DoesNotContain("REST API", update.UserMessage);
    Assert.DoesNotContain("SB", update.UserMessage);
    Assert.Empty(calls);
  }

  [Fact]
  public async Task BlankProduct_FailsTheStep()
  {
    options.Environments[ApimEnvironmentName.SB].Products["3PL"] = "  ";

    await CreateHandler().HandleCreateSubscriptionAsync(Message(), 1, CancellationToken.None);

    SinglePublished(ServiceBusPublisher.EventTypes.StepFailed);
    Assert.Empty(calls);
  }

  [Fact]
  public async Task ProductMissingInSecondEnvironment_StillCreatesNothing()
  {
    options.Environments[ApimEnvironmentName.QA].Products.Clear();

    await CreateHandler().HandleCreateSubscriptionAsync(Message(BothEnvironments), 1, CancellationToken.None);

    SinglePublished(ServiceBusPublisher.EventTypes.StepFailed);
    Assert.Empty(calls);
  }

  // ---------- subscription exists ----------

  [Fact]
  public async Task ExistingSubscription_FailsTheStepAndCreatesNothing()
  {
    azure.Setup(a => a.GetSubscription("sub-sb", "rg-sb", "apim-sb", "3PL-AcmeLogistics")).ReturnsAsync(SomeoneElses);

    await CreateHandler().HandleCreateSubscriptionAsync(Message(), 1, CancellationToken.None);

    var update = SinglePublished(ServiceBusPublisher.EventTypes.StepFailed);
    Assert.Equal(StepErrorCodes.AlreadyExists, update.ErrorCode);
    Assert.DoesNotContain("3PL-AcmeLogistics", update.UserMessage);
    Assert.DoesNotContain("SB", update.UserMessage);
    azure.Verify(a => a.CreateSubscription(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
      It.IsAny<string>(), It.IsAny<string>()), Times.Never);
  }

  [Fact]
  public async Task ExistingSubscriptionInSecondEnvironment_CreatesNothingInTheFirst()
  {
    azure.Setup(a => a.GetSubscription("sub-qa", "rg-qa", "apim-qa", "3PL-AcmeLogistics")).ReturnsAsync(SomeoneElses);

    await CreateHandler().HandleCreateSubscriptionAsync(Message(BothEnvironments), 1, CancellationToken.None);

    var update = SinglePublished(ServiceBusPublisher.EventTypes.StepFailed);
    Assert.Equal(StepErrorCodes.AlreadyExists, update.ErrorCode);
    Assert.DoesNotContain(calls, c => c.StartsWith("create:"));
    Assert.DoesNotContain(calls, c => c.StartsWith("delete:"));
  }

  [Fact]
  public async Task ExistingSubscription_IsNeverOverwrittenOrDeleted()
  {
    azure.Setup(a => a.GetSubscription(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
      It.IsAny<string>())).ReturnsAsync(SomeoneElses);

    await CreateHandler().HandleCreateSubscriptionAsync(Message(BothEnvironments), 1, CancellationToken.None);

    azure.Verify(a => a.DeleteSubscription(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
      It.IsAny<string>()), Times.Never);
  }

  // ---------- redelivery: the subscription was created by this order before ----------

  private void SetupExisting(string env, DateTimeOffset? created, string product)
  {
    var existing = new CreatedSubscription("3PL-AcmeLogistics", "Existing display", "active", created,
      $"/subscriptions/x/products/{product}");
    azure.Setup(a => a.GetSubscription($"sub-{env}", $"rg-{env}", $"apim-{env}", "3PL-AcmeLogistics"))
      .ReturnsAsync(existing);
  }

  [Fact]
  public async Task Redelivery_SubscriptionCreatedAfterTheOrder_CompletesWithoutCreatingAgain()
  {
    SetupExisting("sb", OrderCreatedAt.AddSeconds(5), "product-sb");

    await CreateHandler().HandleCreateSubscriptionAsync(Message(), 2, CancellationToken.None);

    var update = SinglePublished(ServiceBusPublisher.EventTypes.StepCompleted);
    var result = update.Result!.Value.Deserialize<ApimStepResult>(new JsonSerializerOptions(JsonSerializerDefaults.Web));
    var entry = Assert.Single(result!.Results);
    Assert.Equal("3PL-AcmeLogistics", entry.ApimSubscriptionName);
    Assert.Equal("Existing display", entry.DisplayName);
    Assert.Equal("product-sb", entry.ApiProduct);
    Assert.DoesNotContain(calls, c => c.StartsWith("create:"));
  }

  [Fact]
  public async Task Redelivery_StillSavesTheKey_InCaseTheEarlierDeliveryStoppedBeforeIt()
  {
    SetupExisting("sb", OrderCreatedAt.AddSeconds(5), "product-sb");

    await CreateHandler().HandleCreateSubscriptionAsync(Message(), 2, CancellationToken.None);

    var secret = Assert.Single(secrets);
    Assert.Equal(SbVault, secret.Vault);
    Assert.Equal("3PL-AcmeLogistics-SB", secret.Name);
    Assert.Equal(PrimaryKey, secret.Value);
  }

  [Fact]
  public async Task Redelivery_AllowsTheAzureClockToBeALittleBehind()
  {
    SetupExisting("sb", OrderCreatedAt.AddMinutes(-2), "product-sb");

    await CreateHandler().HandleCreateSubscriptionAsync(Message(), 2, CancellationToken.None);

    SinglePublished(ServiceBusPublisher.EventTypes.StepCompleted);
  }

  [Theory]
  [InlineData(-60, "product-sb")] // created an hour before the order
  [InlineData(5, "other-product")] // created after the order, but on another product
  public async Task ExistingSubscription_NotFromThisOrder_FailsTheStep(int minutesAfterOrder, string product)
  {
    SetupExisting("sb", OrderCreatedAt.AddMinutes(minutesAfterOrder), product);

    await CreateHandler().HandleCreateSubscriptionAsync(Message(), 1, CancellationToken.None);

    var update = SinglePublished(ServiceBusPublisher.EventTypes.StepFailed);
    Assert.Equal(StepErrorCodes.AlreadyExists, update.ErrorCode);
    Assert.DoesNotContain(calls, c => c.StartsWith("create:") || c.StartsWith("secret:"));
  }

  [Fact]
  public async Task MessageWithoutOrderTime_NeverClaimsAnExistingSubscription()
  {
    SetupExisting("sb", OrderCreatedAt.AddSeconds(5), "product-sb");
    var message = Message() with { OrderCreatedAt = default };

    await CreateHandler().HandleCreateSubscriptionAsync(message, 2, CancellationToken.None);

    Assert.Equal(StepErrorCodes.AlreadyExists, SinglePublished(ServiceBusPublisher.EventTypes.StepFailed).ErrorCode);
  }

  [Fact]
  public async Task ExistingSubscription_WithoutACreatedDate_FailsTheStep()
  {
    SetupExisting("sb", created: null, "product-sb");

    await CreateHandler().HandleCreateSubscriptionAsync(Message(), 1, CancellationToken.None);

    Assert.Equal(StepErrorCodes.AlreadyExists, SinglePublished(ServiceBusPublisher.EventTypes.StepFailed).ErrorCode);
  }

  [Fact]
  public async Task Redelivery_WithOneEnvironmentDone_CreatesOnlyTheOtherAndReportsBoth()
  {
    SetupExisting("sb", OrderCreatedAt.AddSeconds(5), "product-sb");

    await CreateHandler().HandleCreateSubscriptionAsync(Message(BothEnvironments), 2, CancellationToken.None);

    var update = SinglePublished(ServiceBusPublisher.EventTypes.StepCompleted);
    var result = update.Result!.Value.Deserialize<ApimStepResult>(new JsonSerializerOptions(JsonSerializerDefaults.Web));
    Assert.Equal([ApimEnvironmentName.SB, ApimEnvironmentName.QA], result!.Results.Select(r => r.Environment));
    Assert.DoesNotContain("create:apim-sb", calls);
    Assert.Contains("create:apim-qa", calls);
  }

  [Fact]
  public async Task Redelivery_FailureInTheNewEnvironment_DoesNotDeleteTheOneCreatedBefore()
  {
    SetupExisting("sb", OrderCreatedAt.AddSeconds(5), "product-sb");
    SetupCreateThrows("apim-qa", new HttpRequestException("bad request", null, HttpStatusCode.BadRequest));

    await CreateHandler().HandleCreateSubscriptionAsync(Message(BothEnvironments), 2, CancellationToken.None);

    SinglePublished(ServiceBusPublisher.EventTypes.StepFailed);
    Assert.DoesNotContain(calls, c => c.StartsWith("delete:"));
  }

  // ---------- permanent failures ----------

  [Fact]
  public async Task PermanentFailure_PublishesStepFailedWithAGenericCodeAndText()
  {
    SetupCreateThrows("apim-sb", new HttpRequestException("Forbidden", null, HttpStatusCode.Forbidden));
    var message = Message();

    await CreateHandler().HandleCreateSubscriptionAsync(message, 1, CancellationToken.None);

    var update = SinglePublished(ServiceBusPublisher.EventTypes.StepFailed);
    Assert.Equal(message.OrderId, update.OrderId);
    Assert.Equal("apim-service", update.ServiceName);
    Assert.False(update.Succeeded);
    Assert.Null(update.Result);
    Assert.Equal(StepErrorCodes.Unexpected, update.ErrorCode);
    Assert.Equal(StepErrorMessages.Unexpected, update.UserMessage);
    Assert.DoesNotContain("Forbidden", update.UserMessage);
  }

  [Theory]
  [InlineData(1)]
  [InlineData(MaxDeliveryCount - 1)]
  public async Task PermanentFailure_FailsImmediatelyOnAnyDelivery(int deliveryCount)
  {
    SetupCreateThrows("apim-sb", new HttpRequestException("Bad request", null, HttpStatusCode.BadRequest));

    await CreateHandler().HandleCreateSubscriptionAsync(Message(), deliveryCount, CancellationToken.None);

    SinglePublished(ServiceBusPublisher.EventTypes.StepFailed);
  }

  [Fact]
  public async Task OtherException_IsAPermanentFailure()
  {
    SetupCreateThrows("apim-sb", new InvalidOperationException("Something is wrong"));

    await CreateHandler().HandleCreateSubscriptionAsync(Message(), 1, CancellationToken.None);

    var update = SinglePublished(ServiceBusPublisher.EventTypes.StepFailed);
    Assert.Equal(StepErrorCodes.Unexpected, update.ErrorCode);
    Assert.DoesNotContain("Something is wrong", update.UserMessage);
  }

  [Fact]
  public async Task Failure_NeverPutsTheKeyInTheUserMessage()
  {
    SetupSetSecretThrows(SbVault, new InvalidOperationException("Could not save the secret"));

    await CreateHandler().HandleCreateSubscriptionAsync(Message(), 1, CancellationToken.None);

    var update = SinglePublished(ServiceBusPublisher.EventTypes.StepFailed);
    Assert.DoesNotContain(PrimaryKey, update.UserMessage);
  }

  // ---------- rollback ----------

  [Fact]
  public async Task Failure_WhenCreatingInSecondEnvironment_DeletesTheFirstSubscription()
  {
    SetupCreateThrows("apim-qa", new HttpRequestException("Forbidden", null, HttpStatusCode.Forbidden));

    await CreateHandler().HandleCreateSubscriptionAsync(Message(BothEnvironments), 1, CancellationToken.None);

    azure.Verify(a => a.DeleteSubscription("sub-sb", "rg-sb", "apim-sb", "3PL-AcmeLogistics"), Times.Once);
    azure.Verify(a => a.DeleteSubscription("sub-qa", It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()),
      Times.Never);
    var update = SinglePublished(ServiceBusPublisher.EventTypes.StepFailed);
    Assert.Equal(StepErrorCodes.Unexpected, update.ErrorCode);
  }

  [Fact]
  public async Task Failure_WhenCreatingInFirstEnvironment_HasNothingToDelete()
  {
    SetupCreateThrows("apim-sb", new HttpRequestException("Forbidden", null, HttpStatusCode.Forbidden));

    await CreateHandler().HandleCreateSubscriptionAsync(Message(BothEnvironments), 1, CancellationToken.None);

    azure.Verify(a => a.DeleteSubscription(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
      It.IsAny<string>()), Times.Never);
  }

  [Fact]
  public async Task Failure_WhenReadingTheKey_DeletesTheSubscriptionJustCreated()
  {
    SetupGetKeyThrows("apim-sb", new HttpRequestException("Forbidden", null, HttpStatusCode.Forbidden));

    await CreateHandler().HandleCreateSubscriptionAsync(Message(), 1, CancellationToken.None);

    azure.Verify(a => a.DeleteSubscription("sub-sb", "rg-sb", "apim-sb", "3PL-AcmeLogistics"), Times.Once);
    SinglePublished(ServiceBusPublisher.EventTypes.StepFailed);
  }

  [Fact]
  public async Task Failure_WhenSavingTheSecret_DeletesTheSubscriptionJustCreated()
  {
    SetupSetSecretThrows(SbVault, new InvalidOperationException("Could not save the secret"));

    await CreateHandler().HandleCreateSubscriptionAsync(Message(), 1, CancellationToken.None);

    azure.Verify(a => a.DeleteSubscription("sub-sb", "rg-sb", "apim-sb", "3PL-AcmeLogistics"), Times.Once);
  }

  [Fact]
  public async Task Failure_WhenSavingTheSecretInSecondEnvironment_DeletesBothSubscriptions()
  {
    SetupSetSecretThrows(QaVault, new InvalidOperationException("Could not save the secret"));

    await CreateHandler().HandleCreateSubscriptionAsync(Message(BothEnvironments), 1, CancellationToken.None);

    Assert.Contains("delete:apim-sb", calls);
    Assert.Contains("delete:apim-qa", calls);
  }

  [Fact]
  public async Task RollbackFailure_DoesNotHideTheOriginalError()
  {
    SetupCreateThrows("apim-qa", new HttpRequestException("Original error", null, HttpStatusCode.Forbidden));
    SetupDeleteThrows("apim-sb", new HttpRequestException("Delete failed", null, HttpStatusCode.InternalServerError));

    await CreateHandler().HandleCreateSubscriptionAsync(Message(BothEnvironments), 1, CancellationToken.None);

    var update = SinglePublished(ServiceBusPublisher.EventTypes.StepFailed);
    Assert.Equal(StepErrorCodes.Unexpected, update.ErrorCode);
    Assert.DoesNotContain("Original error", update.UserMessage);
  }

  [Fact]
  public async Task RollbackFailure_DoesNotStopTheRestOfTheRollback()
  {
    options.Environments[ApimEnvironmentName.DEV] = Environment("dev", "https://kv-dev.vault.azure.net/");
    SetupCreateThrows("apim-qa", new HttpRequestException("Forbidden", null, HttpStatusCode.Forbidden));
    SetupDeleteThrows("apim-dev", new HttpRequestException("Delete failed", null, HttpStatusCode.InternalServerError));

    await CreateHandler().HandleCreateSubscriptionAsync(
      Message([ApimEnvironmentName.DEV, ApimEnvironmentName.SB, ApimEnvironmentName.QA]), 1, CancellationToken.None);

    // The delete in DEV throws, so only the call itself can be checked there.
    azure.Verify(a => a.DeleteSubscription("sub-dev", "rg-dev", "apim-dev", "3PL-AcmeLogistics"), Times.Once);
    Assert.Contains("delete:apim-sb", calls);
  }

  // ---------- transient failures ----------

  public static TheoryData<Exception> TransientExceptions => new()
  {
    new HttpRequestException("Network down"),
    new HttpRequestException("Request timeout", null, HttpStatusCode.RequestTimeout),
    new HttpRequestException("Too many requests", null, HttpStatusCode.TooManyRequests),
    new HttpRequestException("Server error", null, HttpStatusCode.InternalServerError),
    new HttpRequestException("Service unavailable", null, HttpStatusCode.ServiceUnavailable),
    new RequestFailedException(408, "Request timeout"),
    new RequestFailedException(429, "Too many requests"),
    new RequestFailedException(503, "Service unavailable"),
    new TimeoutException("Timed out")
  };

  [Theory]
  [MemberData(nameof(TransientExceptions))]
  public async Task TransientFailure_BeforeLastDelivery_ThrowsTransientAndPublishesNothing(Exception failure)
  {
    SetupCreateThrows("apim-sb", failure);

    var thrown = await Assert.ThrowsAsync<TransientStepException>(() =>
      CreateHandler().HandleCreateSubscriptionAsync(Message(), 1, CancellationToken.None));

    Assert.Same(failure, thrown.InnerException);
    Assert.Empty(published);
  }

  [Theory]
  [MemberData(nameof(TransientExceptions))]
  public async Task TransientFailure_OnLastDelivery_FailsTheStep(Exception failure)
  {
    SetupCreateThrows("apim-sb", failure);

    await CreateHandler().HandleCreateSubscriptionAsync(Message(), MaxDeliveryCount, CancellationToken.None);

    var update = SinglePublished(ServiceBusPublisher.EventTypes.StepFailed);
    Assert.False(update.Succeeded);
    Assert.Equal(StepErrorCodes.TemporaryFailure, update.ErrorCode);
    Assert.Equal(StepErrorMessages.TemporaryFailure, update.UserMessage);
  }

  [Fact]
  public async Task TransientFailure_BeyondLastDelivery_FailsTheStep()
  {
    SetupCreateThrows("apim-sb", new HttpRequestException("Server error", null, HttpStatusCode.InternalServerError));

    await CreateHandler().HandleCreateSubscriptionAsync(Message(), MaxDeliveryCount + 1, CancellationToken.None);

    SinglePublished(ServiceBusPublisher.EventTypes.StepFailed);
  }

  [Fact]
  public async Task TransientFailure_RollsBackBeforeItIsRetried()
  {
    SetupCreateThrows("apim-qa", new HttpRequestException("Server error", null, HttpStatusCode.InternalServerError));

    await Assert.ThrowsAsync<TransientStepException>(() =>
      CreateHandler().HandleCreateSubscriptionAsync(Message(BothEnvironments), 2, CancellationToken.None));

    azure.Verify(a => a.DeleteSubscription("sub-sb", "rg-sb", "apim-sb", "3PL-AcmeLogistics"), Times.Once);
  }

  [Fact]
  public async Task TransientFailure_WhenSavingTheSecret_IsRetriedToo()
  {
    SetupSetSecretThrows(SbVault, new RequestFailedException(503, "Service unavailable"));

    await Assert.ThrowsAsync<TransientStepException>(() =>
      CreateHandler().HandleCreateSubscriptionAsync(Message(), 1, CancellationToken.None));

    azure.Verify(a => a.DeleteSubscription("sub-sb", "rg-sb", "apim-sb", "3PL-AcmeLogistics"), Times.Once);
    Assert.Empty(published);
  }

  [Fact]
  public async Task TransientFailure_LimitFollowsTheConfiguredMaxDeliveryCount()
  {
    options.MaxDeliveryCount = 2;
    SetupCreateThrows("apim-sb", new HttpRequestException("Server error", null, HttpStatusCode.InternalServerError));

    await Assert.ThrowsAsync<TransientStepException>(() =>
      CreateHandler().HandleCreateSubscriptionAsync(Message(), 1, CancellationToken.None));

    await CreateHandler().HandleCreateSubscriptionAsync(Message(), 2, CancellationToken.None);
    SinglePublished(ServiceBusPublisher.EventTypes.StepFailed);
  }

  [Theory]
  [InlineData(HttpStatusCode.BadRequest)]
  [InlineData(HttpStatusCode.Unauthorized)]
  [InlineData(HttpStatusCode.Forbidden)]
  [InlineData(HttpStatusCode.NotFound)]
  [InlineData(HttpStatusCode.Conflict)]
  public async Task ClientErrors_AreNotTransient(HttpStatusCode status)
  {
    SetupCreateThrows("apim-sb", new HttpRequestException("Client error", null, status));

    await CreateHandler().HandleCreateSubscriptionAsync(Message(), 1, CancellationToken.None);

    SinglePublished(ServiceBusPublisher.EventTypes.StepFailed);
  }

  [Theory]
  [InlineData(400)]
  [InlineData(403)]
  [InlineData(409)]
  public async Task RequestFailedClientErrors_AreNotTransient(int status)
  {
    SetupSetSecretThrows(SbVault, new RequestFailedException(status, "Client error"));

    await CreateHandler().HandleCreateSubscriptionAsync(Message(), 1, CancellationToken.None);

    SinglePublished(ServiceBusPublisher.EventTypes.StepFailed);
  }

  [Fact]
  public async Task BusinessErrors_AreNeverRetried()
  {
    azure.Setup(a => a.GetSubscription(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
      It.IsAny<string>())).ReturnsAsync(SomeoneElses);

    await CreateHandler().HandleCreateSubscriptionAsync(Message(), 1, CancellationToken.None);

    SinglePublished(ServiceBusPublisher.EventTypes.StepFailed);
  }

  // ---------- cancellation ----------

  [Fact]
  public async Task Cancellation_IsNotReportedAsAFailedStep()
  {
    SetupCreateThrows("apim-sb", new OperationCanceledException());

    await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
      CreateHandler().HandleCreateSubscriptionAsync(Message(), 1, CancellationToken.None));

    Assert.Empty(published);
  }

  [Fact]
  public async Task Cancellation_StillRollsBackWhatWasCreated()
  {
    SetupCreateThrows("apim-qa", new OperationCanceledException());

    await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
      CreateHandler().HandleCreateSubscriptionAsync(Message(BothEnvironments), 1, CancellationToken.None));

    azure.Verify(a => a.DeleteSubscription("sub-sb", "rg-sb", "apim-sb", "3PL-AcmeLogistics"), Times.Once);
  }

  // ---------- publishing ----------

  [Fact]
  public async Task PublishingFailure_IsNotSwallowed()
  {
    publisher
      .Setup(p => p.PublishAsync(It.IsAny<string>(), It.IsAny<OrderStepUpdated>(), It.IsAny<string?>(),
        It.IsAny<IDictionary<string, object>?>(), It.IsAny<CancellationToken>()))
      .ThrowsAsync(new InvalidOperationException("Service Bus is down"));

    // The message must not be completed, so Service Bus delivers it again.
    await Assert.ThrowsAsync<InvalidOperationException>(() =>
      CreateHandler().HandleCreateSubscriptionAsync(Message(), 1, CancellationToken.None));
  }
}
