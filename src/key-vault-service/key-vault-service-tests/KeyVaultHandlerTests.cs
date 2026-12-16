using System.Text.Json;
using Azure;
using key_vault_service_worker;
using key_vault_service_worker.Clients;
using Messaging;
using Messaging.Contracts;
using Messaging.Dtos;
using Messaging.Dtos.ServiceBusMessages;
using Messaging.Dtos.StepResults;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace key_vault_service_tests;

public class KeyVaultHandlerTests
{
  private const string SbVault = "https://kv-sb.vault.azure.net/";
  private const string QaVault = "https://kv-qa.vault.azure.net/";
  private const int MaxDeliveryCount = 5;

  private readonly Mock<IKeyVaultClient> keyVault = new(MockBehavior.Strict);
  private readonly Mock<IOrderMessagePublisher> publisher = new();
  private readonly List<(string EventType, OrderStepUpdated Payload)> published = [];

  private readonly KeyVaultOptions options = new()
  {
    MaxDeliveryCount = MaxDeliveryCount,
    Environments =
    {
      [ApimEnvironmentName.SB] = new ApimEnvironment { VaultURI = SbVault, SystemID = "SBX" },
      [ApimEnvironmentName.QA] = new ApimEnvironment { VaultURI = QaVault, SystemID = "QSA" }
    }
  };

  public KeyVaultHandlerTests()
  {
    publisher
      .Setup(p => p.PublishAsync(It.IsAny<string>(), It.IsAny<OrderStepUpdated>(), It.IsAny<string?>(),
        It.IsAny<IDictionary<string, object>?>(), It.IsAny<CancellationToken>()))
      .Callback((string eventType, OrderStepUpdated payload, string? _, IDictionary<string, object>? _,
        CancellationToken _) => published.Add((eventType, payload)))
      .Returns(Task.CompletedTask);

    // By default no partner secret exists yet.
    keyVault.Setup(k => k.GetCreatedOnAsync(It.IsAny<string>(), It.IsAny<string>()))
      .ReturnsAsync((DateTimeOffset?)null);
  }

  private static readonly DateTimeOffset OrderCreatedAt = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

  private void SetupExisting(string vault, DateTimeOffset createdOn) =>
    keyVault.Setup(k => k.GetCreatedOnAsync(vault, It.IsAny<string>())).ReturnsAsync(createdOn);

  private KeyVaultHandler CreateHandler() =>
    new(publisher.Object, keyVault.Object, Options.Create(options), NullLogger<KeyVaultHandler>.Instance);

  private static RegisterPartnerTagsMessage Message(
    ApimEnvironmentName[]? environments = null,
    string subscriptionName = "3pl-acme",
    string partnerId = "PL02_3PL",
    List<KeyValuePair<string, string>>? tags = null,
    DateTimeOffset? orderCreatedAt = null) =>
    new(Guid.NewGuid(), "user@example.com", environments ?? [ApimEnvironmentName.SB], subscriptionName, partnerId,
      tags ?? [new("PartnerID", "PL02_3PL"), new("SecurityModelOauth", "Y")], orderCreatedAt ?? OrderCreatedAt);

  private static SecretChange Created() => new(true, new Dictionary<string, string>());

  private void SetupUpsert(string vault, SecretChange change) =>
    keyVault.Setup(k => k.UpsertSecretWithTags(vault, It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
        It.IsAny<List<KeyValuePair<string, string>>>()))
      .ReturnsAsync(change);

  private void SetupUpsertThrows(string vault, Exception exception) =>
    keyVault.Setup(k => k.UpsertSecretWithTags(vault, It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
        It.IsAny<List<KeyValuePair<string, string>>>()))
      .ThrowsAsync(exception);

  private void SetupUndo(string vault) =>
    keyVault.Setup(k => k.UndoSecretChange(vault, It.IsAny<string>(), It.IsAny<SecretChange>()))
      .Returns(Task.CompletedTask);

  private OrderStepUpdated SinglePublished(string expectedEventType)
  {
    var (eventType, payload) = Assert.Single(published);
    Assert.Equal(expectedEventType, eventType);
    return payload;
  }

  // ---------- happy path ----------
  private static bool IsValidGuid(string value)
  {
    return Guid.TryParse(value, out _);
  }

  [Fact]
  public async Task Success_CreatesPartnerSecretNamedAfterSubscription()
  {
    SetupUpsert(SbVault, Created());

    await CreateHandler().HandleTagRegistrationAsync(Message(), 1, CancellationToken.None);

    keyVault.Verify(k => k.UpsertSecretWithTags(SbVault, "3pl-acme", It.Is<string>(value => IsValidGuid(value)),
      "3PL:PartnerID:PL02-3PL",
      It.IsAny<List<KeyValuePair<string, string>>>()), Times.Once);
  }

  [Fact]
  public async Task Success_ContentTypeReplacesUnderscoreWithHyphen()
  {
    string? contentType = null;
    keyVault.Setup(k => k.UpsertSecretWithTags(SbVault, It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
        It.IsAny<List<KeyValuePair<string, string>>>()))
      .Callback((string _, string _, string _, string ct, List<KeyValuePair<string, string>> _) => contentType = ct)
      .ReturnsAsync(Created());

    await CreateHandler().HandleTagRegistrationAsync(Message(partnerId: "UK88_3PL"), 1, CancellationToken.None);

    Assert.Equal("3PL:PartnerID:UK88-3PL", contentType);
  }

  [Fact]
  public async Task Success_AddsSystemIdOfTheEnvironmentToTheTags()
  {
    List<KeyValuePair<string, string>>? tags = null;
    keyVault.Setup(k => k.UpsertSecretWithTags(SbVault, It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
        It.IsAny<List<KeyValuePair<string, string>>>()))
      .Callback((string _, string _, string _, string _, List<KeyValuePair<string, string>> t) => tags = t)
      .ReturnsAsync(Created());

    await CreateHandler().HandleTagRegistrationAsync(Message(), 1, CancellationToken.None);

    Assert.NotNull(tags);
    Assert.Contains(new KeyValuePair<string, string>("PartnerID", "PL02_3PL"), tags);
    Assert.Contains(new KeyValuePair<string, string>("SecurityModelOauth", "Y"), tags);
    Assert.Contains(new KeyValuePair<string, string>("SystemID", "SBX"), tags);
    Assert.Equal(3, tags.Count);
  }

  [Fact]
  public async Task Success_DoesNotAddSystemIdWhenNoneIsConfigured()
  {
    options.Environments[ApimEnvironmentName.SB].SystemID = "";
    List<KeyValuePair<string, string>>? tags = null;
    keyVault.Setup(k => k.UpsertSecretWithTags(SbVault, It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
        It.IsAny<List<KeyValuePair<string, string>>>()))
      .Callback((string _, string _, string _, string _, List<KeyValuePair<string, string>> t) => tags = t)
      .ReturnsAsync(Created());

    await CreateHandler().HandleTagRegistrationAsync(Message(), 1, CancellationToken.None);

    Assert.NotNull(tags);
    Assert.DoesNotContain(tags, t => t.Key == "SystemID");
  }

  [Fact]
  public async Task Success_DoesNotChangeTheTagsOfTheMessage()
  {
    SetupUpsert(SbVault, Created());
    var message = Message();

    await CreateHandler().HandleTagRegistrationAsync(message, 1, CancellationToken.None);

    Assert.DoesNotContain(message.Tags, t => t.Key == "SystemID");
  }

  [Fact]
  public async Task Success_PublishesStepCompletedWithKeyNameAndTags()
  {
    SetupUpsert(SbVault, Created());
    var message = Message();

    await CreateHandler().HandleTagRegistrationAsync(message, 1, CancellationToken.None);

    var update = SinglePublished(ServiceBusPublisher.EventTypes.StepCompleted);
    Assert.Equal(message.OrderId, update.OrderId);
    Assert.Equal(message.RequestedBy, update.RequestedBy);
    Assert.Equal("key-vault-service", update.ServiceName);
    Assert.True(update.Succeeded);
    Assert.Null(update.ErrorCode);
    Assert.Null(update.UserMessage);

    var result =
      update.Result!.Value.Deserialize<KeyVaultStepResult>(new JsonSerializerOptions(JsonSerializerDefaults.Web));
    var entry = Assert.Single(result!.Results);
    Assert.Equal(ApimEnvironmentName.SB, entry.Environment);
    Assert.Equal("3pl-acme", entry.KeyName);
    Assert.Contains(new KeyValuePair<string, string>("SystemID", "SBX"), entry.TagsSet);
  }

  [Fact]
  public async Task Success_HandlesEveryEnvironmentInItsOwnVault()
  {
    SetupUpsert(SbVault, Created());
    SetupUpsert(QaVault, Created());

    await CreateHandler().HandleTagRegistrationAsync(
      Message([ApimEnvironmentName.SB, ApimEnvironmentName.QA]), 1, CancellationToken.None);

    keyVault.Verify(k => k.UpsertSecretWithTags(SbVault, "3pl-acme", It.IsAny<string>(), It.IsAny<string>(),
      It.Is<List<KeyValuePair<string, string>>>(t => t.Contains(new("SystemID", "SBX")))), Times.Once);
    keyVault.Verify(k => k.UpsertSecretWithTags(QaVault, "3pl-acme", It.IsAny<string>(), It.IsAny<string>(),
      It.Is<List<KeyValuePair<string, string>>>(t => t.Contains(new("SystemID", "QSA")))), Times.Once);

    var update = SinglePublished(ServiceBusPublisher.EventTypes.StepCompleted);
    var result =
      update.Result!.Value.Deserialize<KeyVaultStepResult>(new JsonSerializerOptions(JsonSerializerDefaults.Web));
    Assert.Equal([ApimEnvironmentName.SB, ApimEnvironmentName.QA], result!.Results.Select(r => r.Environment));
  }

  [Fact]
  public async Task Success_DoesNotRollBack()
  {
    SetupUpsert(SbVault, Created());

    await CreateHandler().HandleTagRegistrationAsync(Message(), 1, CancellationToken.None);

    keyVault.Verify(k => k.UndoSecretChange(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<SecretChange>()),
      Times.Never);
  }

  // ---------- configuration ----------

  [Fact]
  public async Task UnconfiguredEnvironment_FailsTheStepBeforeAnythingIsChanged()
  {
    // DEV is not in the configuration. SB is, but must not be touched because DEV is resolved first.
    await CreateHandler().HandleTagRegistrationAsync(
      Message([ApimEnvironmentName.DEV, ApimEnvironmentName.SB]), 1, CancellationToken.None);

    keyVault.VerifyNoOtherCalls();
    var update = SinglePublished(ServiceBusPublisher.EventTypes.StepFailed);
    Assert.False(update.Succeeded);
    Assert.Equal(StepErrorCodes.ConfigMissing, update.ErrorCode);
    Assert.DoesNotContain("DEV", update.UserMessage);
  }

  [Fact]
  public async Task UnconfiguredEnvironmentAfterAConfiguredOne_StillChangesNothing()
  {
    await CreateHandler().HandleTagRegistrationAsync(
      Message([ApimEnvironmentName.SB, ApimEnvironmentName.PROD]), 1, CancellationToken.None);

    keyVault.VerifyNoOtherCalls();
    SinglePublished(ServiceBusPublisher.EventTypes.StepFailed);
  }

  // ---------- existing partner secret ----------

  private void VerifyNoUpsert() =>
    keyVault.Verify(k => k.UpsertSecretWithTags(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
      It.IsAny<string>(), It.IsAny<List<KeyValuePair<string, string>>>()), Times.Never);

  [Fact]
  public async Task ExistingSecret_CreatedBeforeTheOrder_FailsWithAlreadyExistsAndChangesNothing()
  {
    SetupExisting(SbVault, OrderCreatedAt.AddDays(-30));

    await CreateHandler().HandleTagRegistrationAsync(Message(), 1, CancellationToken.None);

    VerifyNoUpsert();
    var update = SinglePublished(ServiceBusPublisher.EventTypes.StepFailed);
    Assert.Equal(StepErrorCodes.AlreadyExists, update.ErrorCode);
    Assert.Equal(StepErrorMessages.AlreadyExists, update.UserMessage);
  }

  [Fact]
  public async Task ExistingSecret_InSecondEnvironment_LeavesTheFirstUntouched()
  {
    SetupExisting(QaVault, OrderCreatedAt.AddDays(-30));

    await CreateHandler().HandleTagRegistrationAsync(
      Message([ApimEnvironmentName.SB, ApimEnvironmentName.QA]), 1, CancellationToken.None);

    VerifyNoUpsert();
    keyVault.Verify(k => k.UndoSecretChange(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<SecretChange>()),
      Times.Never);
    Assert.Equal(StepErrorCodes.AlreadyExists, SinglePublished(ServiceBusPublisher.EventTypes.StepFailed).ErrorCode);
  }

  [Fact]
  public async Task ExistingSecret_CreatedAfterTheOrder_IsThisOrdersOwnAndTheStepCompletes()
  {
    // An earlier delivery created the secret, then the step was retried.
    SetupExisting(SbVault, OrderCreatedAt.AddMinutes(2));
    SetupUpsert(SbVault, new SecretChange(false, new Dictionary<string, string>()));

    await CreateHandler().HandleTagRegistrationAsync(Message(), 2, CancellationToken.None);

    keyVault.Verify(k => k.UpsertSecretWithTags(SbVault, "3pl-acme", It.IsAny<string>(), It.IsAny<string>(),
      It.IsAny<List<KeyValuePair<string, string>>>()), Times.Once);
    SinglePublished(ServiceBusPublisher.EventTypes.StepCompleted);
  }

  [Fact]
  public async Task ExistingSecret_WithinTheClockSkew_IsThisOrdersOwn()
  {
    SetupExisting(SbVault, OrderCreatedAt.AddMinutes(-4));
    SetupUpsert(SbVault, new SecretChange(false, new Dictionary<string, string>()));

    await CreateHandler().HandleTagRegistrationAsync(Message(), 2, CancellationToken.None);

    SinglePublished(ServiceBusPublisher.EventTypes.StepCompleted);
  }

  [Fact]
  public async Task ExistingSecret_JustOutsideTheClockSkew_BelongsToSomethingElse()
  {
    SetupExisting(SbVault, OrderCreatedAt.AddMinutes(-6));

    await CreateHandler().HandleTagRegistrationAsync(Message(), 1, CancellationToken.None);

    VerifyNoUpsert();
    Assert.Equal(StepErrorCodes.AlreadyExists, SinglePublished(ServiceBusPublisher.EventTypes.StepFailed).ErrorCode);
  }

  [Fact]
  public async Task ExistingSecret_MessageWithoutOrderTime_NeverClaimsIt()
  {
    SetupExisting(SbVault, OrderCreatedAt.AddMinutes(2));

    await CreateHandler().HandleTagRegistrationAsync(Message(orderCreatedAt: default(DateTimeOffset)), 1,
      CancellationToken.None);

    VerifyNoUpsert();
    Assert.Equal(StepErrorCodes.AlreadyExists, SinglePublished(ServiceBusPublisher.EventTypes.StepFailed).ErrorCode);
  }

  [Fact]
  public async Task ExistenceCheck_TransientFailure_IsRetried()
  {
    keyVault.Setup(k => k.GetCreatedOnAsync(SbVault, It.IsAny<string>()))
      .ThrowsAsync(new RequestFailedException(503, "Service unavailable"));

    await Assert.ThrowsAsync<TransientStepException>(() =>
      CreateHandler().HandleTagRegistrationAsync(Message(), 1, CancellationToken.None));

    VerifyNoUpsert();
    Assert.Empty(published);
  }

  // ---------- permanent failures ----------

  [Fact]
  public async Task PermanentFailure_PublishesStepFailedWithAGenericCodeAndText()
  {
    SetupUpsertThrows(SbVault, new RequestFailedException(403, "Forbidden: no access to secrets"));
    var message = Message();

    await CreateHandler().HandleTagRegistrationAsync(message, 1, CancellationToken.None);

    var update = SinglePublished(ServiceBusPublisher.EventTypes.StepFailed);
    Assert.Equal(message.OrderId, update.OrderId);
    Assert.Equal("key-vault-service", update.ServiceName);
    Assert.False(update.Succeeded);
    Assert.Null(update.Result);
    Assert.Equal(StepErrorCodes.Unexpected, update.ErrorCode);
    Assert.Equal(StepErrorMessages.Unexpected, update.UserMessage);
    Assert.DoesNotContain("no access", update.UserMessage);
  }

  [Theory]
  [InlineData(1)]
  [InlineData(MaxDeliveryCount - 1)]
  public async Task PermanentFailure_FailsImmediatelyOnAnyDelivery(int deliveryCount)
  {
    SetupUpsertThrows(SbVault, new RequestFailedException(400, "Bad request"));

    await CreateHandler().HandleTagRegistrationAsync(Message(), deliveryCount, CancellationToken.None);

    SinglePublished(ServiceBusPublisher.EventTypes.StepFailed);
  }

  [Fact]
  public async Task NonAzureException_IsAPermanentFailure()
  {
    SetupUpsertThrows(SbVault, new InvalidOperationException("Something is wrong"));

    await CreateHandler().HandleTagRegistrationAsync(Message(), 1, CancellationToken.None);

    var update = SinglePublished(ServiceBusPublisher.EventTypes.StepFailed);
    Assert.Equal(StepErrorCodes.Unexpected, update.ErrorCode);
    Assert.DoesNotContain("Something is wrong", update.UserMessage);
  }

  // ---------- rollback ----------

  [Fact]
  public async Task Failure_InSecondEnvironment_UndoesTheFirstWithItsOwnChange()
  {
    var firstChange = new SecretChange(false, new Dictionary<string, string> { ["Old"] = "tag" });
    SetupUpsert(SbVault, firstChange);
    SetupUpsertThrows(QaVault, new RequestFailedException(403, "Forbidden"));
    SetupUndo(SbVault);

    await CreateHandler().HandleTagRegistrationAsync(
      Message([ApimEnvironmentName.SB, ApimEnvironmentName.QA]), 1, CancellationToken.None);

    keyVault.Verify(k => k.UndoSecretChange(SbVault, "3pl-acme", firstChange), Times.Once);
    keyVault.Verify(k => k.UndoSecretChange(QaVault, It.IsAny<string>(), It.IsAny<SecretChange>()), Times.Never);
    var update = SinglePublished(ServiceBusPublisher.EventTypes.StepFailed);
    Assert.Equal(StepErrorCodes.Unexpected, update.ErrorCode);
  }

  [Fact]
  public async Task Failure_InFirstEnvironment_HasNothingToUndo()
  {
    SetupUpsertThrows(SbVault, new RequestFailedException(403, "Forbidden"));

    await CreateHandler().HandleTagRegistrationAsync(
      Message([ApimEnvironmentName.SB, ApimEnvironmentName.QA]), 1, CancellationToken.None);

    keyVault.Verify(k => k.UndoSecretChange(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<SecretChange>()),
      Times.Never);
    keyVault.Verify(k => k.UpsertSecretWithTags(QaVault, It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
      It.IsAny<List<KeyValuePair<string, string>>>()), Times.Never);
  }

  [Fact]
  public async Task RollbackFailure_DoesNotHideTheOriginalError()
  {
    SetupUpsert(SbVault, Created());
    SetupUpsertThrows(QaVault, new RequestFailedException(403, "Original error"));
    keyVault.Setup(k => k.UndoSecretChange(SbVault, It.IsAny<string>(), It.IsAny<SecretChange>()))
      .ThrowsAsync(new RequestFailedException(500, "Undo failed"));

    await CreateHandler().HandleTagRegistrationAsync(
      Message([ApimEnvironmentName.SB, ApimEnvironmentName.QA]), 1, CancellationToken.None);

    var update = SinglePublished(ServiceBusPublisher.EventTypes.StepFailed);
    Assert.Equal(StepErrorCodes.Unexpected, update.ErrorCode);
    Assert.DoesNotContain("Original error", update.UserMessage);
  }

  [Fact]
  public async Task RollbackFailure_DoesNotStopTheRestOfTheRollback()
  {
    options.Environments[ApimEnvironmentName.DEV] =
      new ApimEnvironment { VaultURI = "https://kv-dev.vault.azure.net/" };
    SetupUpsert("https://kv-dev.vault.azure.net/", Created());
    SetupUpsert(SbVault, Created());
    SetupUpsertThrows(QaVault, new RequestFailedException(403, "Forbidden"));
    keyVault.Setup(k =>
        k.UndoSecretChange("https://kv-dev.vault.azure.net/", It.IsAny<string>(), It.IsAny<SecretChange>()))
      .ThrowsAsync(new RequestFailedException(500, "Undo failed"));
    SetupUndo(SbVault);

    await CreateHandler().HandleTagRegistrationAsync(
      Message([ApimEnvironmentName.DEV, ApimEnvironmentName.SB, ApimEnvironmentName.QA]), 1, CancellationToken.None);

    keyVault.Verify(k => k.UndoSecretChange(SbVault, It.IsAny<string>(), It.IsAny<SecretChange>()), Times.Once);
  }

  // ---------- transient failures ----------

  public static TheoryData<Exception> TransientExceptions => new()
  {
    new RequestFailedException(408, "Request timeout"),
    new RequestFailedException(429, "Too many requests"),
    new RequestFailedException(500, "Server error"),
    new RequestFailedException(503, "Service unavailable"),
    new HttpRequestException("Network down"),
    new TimeoutException("Timed out")
  };

  [Theory]
  [MemberData(nameof(TransientExceptions))]
  public async Task TransientFailure_BeforeLastDelivery_ThrowsTransientAndPublishesNothing(Exception failure)
  {
    SetupUpsertThrows(SbVault, failure);

    var thrown = await Assert.ThrowsAsync<TransientStepException>(() =>
      CreateHandler().HandleTagRegistrationAsync(Message(), 1, CancellationToken.None));

    Assert.Same(failure, thrown.InnerException);
    Assert.Empty(published);
  }

  [Theory]
  [MemberData(nameof(TransientExceptions))]
  public async Task TransientFailure_OnLastDelivery_FailsTheStep(Exception failure)
  {
    SetupUpsertThrows(SbVault, failure);

    await CreateHandler().HandleTagRegistrationAsync(Message(), MaxDeliveryCount, CancellationToken.None);

    var update = SinglePublished(ServiceBusPublisher.EventTypes.StepFailed);
    Assert.False(update.Succeeded);
    Assert.Equal(StepErrorCodes.TemporaryFailure, update.ErrorCode);
    Assert.Equal(StepErrorMessages.TemporaryFailure, update.UserMessage);
  }

  [Fact]
  public async Task TransientFailure_BeyondLastDelivery_FailsTheStep()
  {
    SetupUpsertThrows(SbVault, new RequestFailedException(503, "Service unavailable"));

    await CreateHandler().HandleTagRegistrationAsync(Message(), MaxDeliveryCount + 1, CancellationToken.None);

    SinglePublished(ServiceBusPublisher.EventTypes.StepFailed);
  }

  [Fact]
  public async Task TransientFailure_RollsBackBeforeItIsRetried()
  {
    var firstChange = Created();
    SetupUpsert(SbVault, firstChange);
    SetupUpsertThrows(QaVault, new RequestFailedException(503, "Service unavailable"));
    SetupUndo(SbVault);

    await Assert.ThrowsAsync<TransientStepException>(() => CreateHandler().HandleTagRegistrationAsync(
      Message([ApimEnvironmentName.SB, ApimEnvironmentName.QA]), 2, CancellationToken.None));

    keyVault.Verify(k => k.UndoSecretChange(SbVault, "3pl-acme", firstChange), Times.Once);
  }

  [Fact]
  public async Task TransientFailure_LimitFollowsTheConfiguredMaxDeliveryCount()
  {
    options.MaxDeliveryCount = 2;
    SetupUpsertThrows(SbVault, new RequestFailedException(503, "Service unavailable"));

    await Assert.ThrowsAsync<TransientStepException>(() =>
      CreateHandler().HandleTagRegistrationAsync(Message(), 1, CancellationToken.None));

    await CreateHandler().HandleTagRegistrationAsync(Message(), 2, CancellationToken.None);
    SinglePublished(ServiceBusPublisher.EventTypes.StepFailed);
  }

  [Theory]
  [InlineData(404)]
  [InlineData(409)]
  [InlineData(499)]
  public async Task ClientErrors_AreNotTransient(int status)
  {
    SetupUpsertThrows(SbVault, new RequestFailedException(status, "Client error"));

    await CreateHandler().HandleTagRegistrationAsync(Message(), 1, CancellationToken.None);

    SinglePublished(ServiceBusPublisher.EventTypes.StepFailed);
  }

  // ---------- cancellation ----------

  [Fact]
  public async Task Cancellation_IsNotReportedAsAFailedStep()
  {
    SetupUpsertThrows(SbVault, new OperationCanceledException());

    await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
      CreateHandler().HandleTagRegistrationAsync(Message(), 1, CancellationToken.None));

    Assert.Empty(published);
  }

  [Fact]
  public async Task Cancellation_StillRollsBackWhatWasChanged()
  {
    var firstChange = Created();
    SetupUpsert(SbVault, firstChange);
    SetupUpsertThrows(QaVault, new OperationCanceledException());
    SetupUndo(SbVault);

    await Assert.ThrowsAnyAsync<OperationCanceledException>(() => CreateHandler().HandleTagRegistrationAsync(
      Message([ApimEnvironmentName.SB, ApimEnvironmentName.QA]), 1, CancellationToken.None));

    keyVault.Verify(k => k.UndoSecretChange(SbVault, "3pl-acme", firstChange), Times.Once);
  }

  // ---------- publishing ----------

  [Fact]
  public async Task PublishingFailure_IsNotSwallowed()
  {
    SetupUpsert(SbVault, Created());
    publisher
      .Setup(p => p.PublishAsync(It.IsAny<string>(), It.IsAny<OrderStepUpdated>(), It.IsAny<string?>(),
        It.IsAny<IDictionary<string, object>?>(), It.IsAny<CancellationToken>()))
      .ThrowsAsync(new InvalidOperationException("Service Bus is down"));

    // The message must not be completed, so Service Bus delivers it again.
    await Assert.ThrowsAsync<InvalidOperationException>(() =>
      CreateHandler().HandleTagRegistrationAsync(Message(), 1, CancellationToken.None));
  }
}
