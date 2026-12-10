using Entities.Enums;
using Messaging.Dtos;
using PortalBackend.Tests.TestData;
using Services;

namespace PortalBackend.Tests.UnitTests;

public class OrderResultMapperTests
{
  private static readonly StepStatus[] AllCompleted = [StepStatus.Completed, StepStatus.Completed, StepStatus.Completed];

  private static Entities.Order CompletedOrder(string? apimResult, string? keyVaultResult)
  {
    var order = TestOrders.ThreePl(OrderStatus.Completed, AllCompleted);
    order.Step(OrderStepCatalog.Apim).Result = apimResult;
    order.Step(OrderStepCatalog.EntraId).Result = """{"result":"simulated"}""";
    order.Step(OrderStepCatalog.KeyVault).Result = keyVaultResult;
    return order;
  }

  [Theory]
  [InlineData(OrderStatus.Received)]
  [InlineData(OrderStatus.InProgress)]
  [InlineData(OrderStatus.Failed)]
  public void OrderThatIsNotCompleted_HasNoResults(OrderStatus status)
  {
    var order = CompletedOrder(TestOrders.ApimResultJson(ApimEnvironmentName.SB), null);
    order.Status = status;

    Assert.Empty(OrderResultMapper.Map(order));
  }

  [Fact]
  public void CompletedOrder_ShowsApimAndKeyVaultResultsPerEnvironment()
  {
    var order = CompletedOrder(TestOrders.ApimResultJson(ApimEnvironmentName.SB),
      TestOrders.KeyVaultResultJson(ApimEnvironmentName.SB));

    var environment = Assert.Single(OrderResultMapper.Map(order));

    Assert.Equal("Sandbox", environment.Environment);
    Assert.Equal(["Subscription", "API product", "PartnerID"], environment.Items.Select(i => i.Label));
    Assert.Equal([TestOrders.SubscriptionName, "3pl-product", TestOrders.PartnerId],
      environment.Items.Select(i => i.Value));
  }

  [Fact]
  public void EnvironmentsKeepTheOrderTheyFirstAppearIn()
  {
    var order = CompletedOrder(TestOrders.ApimResultJson(ApimEnvironmentName.QA, ApimEnvironmentName.SB),
      TestOrders.KeyVaultResultJson(ApimEnvironmentName.SB, ApimEnvironmentName.QA));

    var result = OrderResultMapper.Map(order);

    Assert.Equal(["Test", "Sandbox"], result.Select(r => r.Environment));
    Assert.All(result, r => Assert.Equal(3, r.Items.Count));
  }

  [Theory]
  [InlineData(ApimEnvironmentName.SB, "Sandbox")]
  [InlineData(ApimEnvironmentName.DEV, "Development")]
  [InlineData(ApimEnvironmentName.QA, "Test")]
  [InlineData(ApimEnvironmentName.PROD, "Production")]
  public void EnvironmentsHaveReadableNames(ApimEnvironmentName environment, string expected)
  {
    var order = CompletedOrder(TestOrders.ApimResultJson(environment), null);

    Assert.Equal(expected, Assert.Single(OrderResultMapper.Map(order)).Environment);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("not json")]
  public void MissingOrInvalidResult_IsSkipped(string? keyVaultResult)
  {
    var order = CompletedOrder(TestOrders.ApimResultJson(ApimEnvironmentName.SB), keyVaultResult);

    var environment = Assert.Single(OrderResultMapper.Map(order));
    Assert.DoesNotContain(environment.Items, i => i.Label == "PartnerID");
  }

  [Fact]
  public void NoUsableResults_GiveAnEmptyList()
  {
    Assert.Empty(OrderResultMapper.Map(CompletedOrder("not json", null)));
  }

  [Fact]
  public void EntraIdResult_IsNotShown()
  {
    var order = CompletedOrder(TestOrders.ApimResultJson(ApimEnvironmentName.SB), null);

    var items = Assert.Single(OrderResultMapper.Map(order)).Items;
    Assert.DoesNotContain(items, i => i.Value.Contains("simulated"));
  }
}
