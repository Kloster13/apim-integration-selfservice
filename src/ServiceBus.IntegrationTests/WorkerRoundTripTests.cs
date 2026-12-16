using Messaging;
using Messaging.Dtos;
using Messaging.Dtos.ServiceBusMessages;
using Messaging.Dtos.StepResults;
using Moq;
using ServiceBus.IntegrationTests.Infrastructure;
using Xunit.Abstractions;
using KeyVaultClient = key_vault_service_worker.Clients.IKeyVaultClient;
using SecretChange = key_vault_service_worker.Clients.SecretChange;

namespace ServiceBus.IntegrationTests;

/// <summary>
/// Each real worker in process with its real consumer and handler (Azure clients mocked): a command on the topic gives
/// a StepCompleted on the portal's subscription, and the command is completed.
/// </summary>
[Collection(ServiceBusCollection.Name)]
[Trait("Category", "ServiceBusIntegration")]
public class WorkerRoundTripTests(ServiceBusFixture bus, ITestOutputHelper output) : ServiceBusTest(bus, output)
{
  private const string SubscriptionName = "3PL-AcmeLogistics";

  [ServiceBusFact]
  public async Task Apim_CreateSubscription_RepliesStepCompletedWithOneResultPerEnvironment()
  {
    var orderId = Guid.NewGuid();
    var apim = new FakeApim();
    await Bus.Publisher.PublishAsync(ServiceBusPublisher.EventTypes.CreateSubscription,
      new CreateSubscriptionMessage(orderId, TestHosts.IntegrationName, "Acme Logistics",
        [ApimEnvironmentName.SB, ApimEnvironmentName.QA], Replies.RequestedBy, DateTimeOffset.UtcNow),
      $"{orderId}-{ServiceBusPublisher.EventTypes.CreateSubscription}");

    var host = await StartAsync(TestHosts.Apim(Logs, apim.Azure.Object, apim.KeyVault.Object));

    var reply = Replies.Completed(Assert.Single(await Bus.WaitForAsync(Topology.Portal, orderId)));
    Assert.True(reply.Succeeded);
    Assert.Equal("apim-service", reply.ServiceName);
    Assert.Equal(orderId, reply.OrderId);
    Assert.Equal(Replies.RequestedBy, reply.RequestedBy);
    Assert.Null(reply.ErrorCode);

    var result = Replies.Result<ApimStepResult>(reply);
    Assert.Equal(new[] { ApimEnvironmentName.SB, ApimEnvironmentName.QA }, result.Results.Select(r => r.Environment));
    Assert.All(result.Results, r =>
    {
      Assert.Equal(SubscriptionName, r.ApimSubscriptionName);
      Assert.Equal(TestHosts.ProductId(r.Environment), r.ApiProduct);
    });

    await host.StopAsync();
    await Bus.AssertSettledAsync(Topology.Apim, orderId);
    await Bus.AssertNoneAsync(Topology.Portal, orderId); // exactly one reply
    apim.KeyVault.Verify(k => k.SetSecretAsync(It.IsAny<string>(), It.IsAny<string>(), FakeApim.PrimaryKey,
      It.IsAny<IReadOnlyDictionary<string, string>>()), Times.Exactly(2));
  }

  [ServiceBusFact]
  public async Task KeyVault_RegisterPartnerTags_RepliesStepCompletedWithOneResultPerEnvironment()
  {
    var orderId = Guid.NewGuid();
    var keyVault = new Mock<KeyVaultClient>();
    keyVault.Setup(k => k.GetCreatedOnAsync(It.IsAny<string>(), It.IsAny<string>()))
      .ReturnsAsync((DateTimeOffset?)null);
    keyVault.Setup(k => k.UpsertSecretWithTags(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
        It.IsAny<string>(), It.IsAny<List<KeyValuePair<string, string>>>()))
      .ReturnsAsync(new SecretChange(true, new Dictionary<string, string>()));

    await Bus.Publisher.PublishAsync(ServiceBusPublisher.EventTypes.RegisterPartnerTags,
      new RegisterPartnerTagsMessage(orderId, Replies.RequestedBy, [ApimEnvironmentName.SB, ApimEnvironmentName.QA],
        SubscriptionName, "PL02_3PL", [new("PartnerID", "PL02_3PL")], DateTimeOffset.UtcNow),
      $"{orderId}-{ServiceBusPublisher.EventTypes.RegisterPartnerTags}");

    var host = await StartAsync(TestHosts.KeyVault(Logs, keyVault.Object));

    var reply = Replies.Completed(Assert.Single(await Bus.WaitForAsync(Topology.Portal, orderId)));
    Assert.True(reply.Succeeded);
    Assert.Equal("key-vault-service", reply.ServiceName);
    Assert.Equal(orderId, reply.OrderId);

    var result = Replies.Result<KeyVaultStepResult>(reply);
    Assert.Equal(new[] { ApimEnvironmentName.SB, ApimEnvironmentName.QA }, result.Results.Select(r => r.Environment));
    Assert.All(result.Results, r =>
    {
      Assert.Equal(SubscriptionName, r.KeyName);
      Assert.Contains(new KeyValuePair<string, string>("PartnerID", "PL02_3PL"), r.TagsSet);
      Assert.Contains(new KeyValuePair<string, string>("SystemID", TestHosts.SystemId(r.Environment)), r.TagsSet);
    });

    await host.StopAsync();
    await Bus.AssertSettledAsync(Topology.KeyVault, orderId);
    await Bus.AssertNoneAsync(Topology.Portal, orderId);
    keyVault.Verify(k => k.UpsertSecretWithTags(It.IsAny<string>(), SubscriptionName, It.IsAny<string>(),
      "3PL:PartnerID:PL02-3PL", It.IsAny<List<KeyValuePair<string, string>>>()), Times.Exactly(2));
  }

  [ServiceBusFact]
  public async Task EntraId_CreateEntraIdAccess_RepliesSimulatedStepCompleted()
  {
    var orderId = Guid.NewGuid();
    await Bus.Publisher.PublishAsync(ServiceBusPublisher.EventTypes.CreateEntraIdAccess,
      new CreateEntraIdAccess(orderId, TestHosts.IntegrationName, Replies.RequestedBy),
      $"{orderId}-{ServiceBusPublisher.EventTypes.CreateEntraIdAccess}");

    var host = await StartAsync(TestHosts.EntraId(Logs));

    var reply = Replies.Completed(Assert.Single(await Bus.WaitForAsync(Topology.Portal, orderId)));
    Assert.True(reply.Succeeded);
    Assert.Equal("entra-id-service", reply.ServiceName);
    Assert.Equal(orderId, reply.OrderId);
    Assert.Equal("Simulated success", Replies.Result<EntraIdStepResult>(reply).Result);

    await host.StopAsync();
    await Bus.AssertSettledAsync(Topology.EntraId, orderId);
    await Bus.AssertNoneAsync(Topology.Portal, orderId);
  }
}
