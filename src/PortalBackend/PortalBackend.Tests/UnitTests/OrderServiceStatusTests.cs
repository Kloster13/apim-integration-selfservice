using Entities.Enums;
using Messaging.Dtos;
using Moq;
using PortalBackend.Tests.TestData;
using Services;
using static Entities.Enums.StepStatus;

namespace PortalBackend.Tests.UnitTests;

public class OrderServiceStatusTests
{
  private readonly OrderServiceHarness h = new();

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("  ")]
  public async Task MissingRequestedBy_IsRejected(string? requestedBy)
  {
    await Assert.ThrowsAsync<ArgumentException>(() => h.Orders.GetOrderStatusAsync(requestedBy));
  }

  [Fact]
  public async Task Orders_AreShownWithReadableStepsAndTheirErrors()
  {
    var order = TestOrders.ThreePl(OrderStatus.Failed, [Completed, Failed, Received]);
    order.Step(Services.OrderStepCatalog.EntraId).UserMessage = "Shown to partner";
    h.OrderRepo.Setup(r => r.GetByRequestedBy(TestOrders.RequestedBy, It.IsAny<CancellationToken>()))
      .ReturnsAsync([order]);

    var status = Assert.Single(await h.Orders.GetOrderStatusAsync(TestOrders.RequestedBy));

    Assert.Equal(order.Id, status.Id);
    Assert.Equal(TestFlows.TypeName, status.IntegrationName);
    Assert.Equal("Acme Logistics", status.PartnerName);
    Assert.Equal("Failed", status.Status);
    Assert.Equal(["API access", "Sign-in credentials", "Partner configuration"],
      status.Steps.Select(s => s.DisplayName));
    Assert.Equal(["Completed", "Failed", "Received"], status.Steps.Select(s => s.Status));
    Assert.Equal("Shown to partner", status.Steps[1].ErrorUserMessage);
    Assert.Empty(status.Results);
  }

  [Fact]
  public async Task CompletedOrder_HasResults()
  {
    var order = TestOrders.ThreePl(OrderStatus.Completed, [Completed, Completed, Completed]);
    order.Step(OrderStepCatalog.Apim).Result = TestOrders.ApimResultJson(ApimEnvironmentName.SB);
    h.OrderRepo.Setup(r => r.GetByRequestedBy(TestOrders.RequestedBy, It.IsAny<CancellationToken>()))
      .ReturnsAsync([order]);

    var status = Assert.Single(await h.Orders.GetOrderStatusAsync(TestOrders.RequestedBy));

    Assert.Equal("Sandbox", Assert.Single(status.Results).Environment);
  }
}
