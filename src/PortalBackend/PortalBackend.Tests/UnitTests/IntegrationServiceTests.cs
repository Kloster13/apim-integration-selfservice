using Contracts.RepositoryContracts;
using Entities;
using Moq;
using Services;

namespace PortalBackend.Tests.UnitTests;

public class IntegrationServiceTests
{
  [Fact]
  public async Task OnlyOrderableTypes_AreReturned()
  {
    var repo = new Mock<IIntegrationTypeRepository>();
    repo.Setup(r => r.GetAllAsync(It.IsAny<CancellationToken>())).ReturnsAsync(
    [
      new IntegrationType { Id = Guid.NewGuid(), Name = "REST API", Description = "Not orderable yet" },
      new IntegrationType { Id = IntegrationTypeIds.ThreePl, Name = "3PL", Description = "3PL partner" }
    ]);

    var result = await new IntegrationService(repo.Object).GetAllIntegrations();

    var single = Assert.Single(result);
    Assert.Equal(IntegrationTypeIds.ThreePl, single.Id);
    Assert.Equal("3PL", single.Name);
    Assert.Equal("3PL partner", single.Description);
  }
}
