using Services;

namespace PortalBackend.Tests.UnitTests;

public class OrderStepCatalogTests
{
  [Theory]
  [InlineData(OrderStepCatalog.Apim, "API access")]
  [InlineData(OrderStepCatalog.EntraId, "Sign-in credentials")]
  [InlineData(OrderStepCatalog.KeyVault, "Partner configuration")]
  public void KnownStep_HasNameAndDescription(string serviceName, string displayName)
  {
    var info = OrderStepCatalog.Describe(serviceName);

    Assert.Equal(displayName, info.DisplayName);
    Assert.False(string.IsNullOrWhiteSpace(info.Description));
  }

  [Fact]
  public void UnknownStep_FallsBackToItsServiceName()
  {
    var info = OrderStepCatalog.Describe("some-new-service");

    Assert.Equal("some-new-service", info.DisplayName);
    Assert.Null(info.Description);
  }
}
