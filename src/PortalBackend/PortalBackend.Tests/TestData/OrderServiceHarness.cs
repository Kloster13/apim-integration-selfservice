using Contracts.Exceptions;
using Contracts.RepositoryContracts;
using Entities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Services;

namespace PortalBackend.Tests.TestData;

/// <summary>A real <see cref="OrderService"/> and <see cref="FlowService"/> on mocked repositories and publisher.</summary>
public class OrderServiceHarness
{
  public Mock<IOrderRepository> OrderRepo { get; } = new();
  public Mock<IIntegrationTypeRepository> IntegrationRepo { get; } = new();
  public Mock<IUnitOfWork> Uow { get; } = new();
  public PublisherSpy Publisher { get; } = new();

  /// <summary>How many times SaveChangesAsync was called, including calls that threw.</summary>
  public int Saves { get; private set; }

  /// <summary>Returns an exception to throw for the given (1-based) save, or null to save normally.</summary>
  public Func<int, Exception?> FailSave { get; set; } = _ => null;

  public OrderServiceHarness()
  {
    Uow.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
      .Returns(() =>
      {
        Saves++;
        return FailSave(Saves) is { } failure ? Task.FromException<int>(failure) : Task.FromResult(1);
      });
  }

  public FlowService Flow => new(IntegrationRepo.Object, OrderRepo.Object);
  public OrderService Orders => new(OrderRepo.Object, Flow, Uow.Object, Publisher.Object, NullLogger<OrderService>.Instance);

  /// <summary>Every lookup of the order by id returns this instance.</summary>
  public void HasOrder(Order order)
  {
    OrderRepo.Setup(r => r.GetByIdAsync(order.Id, It.IsAny<CancellationToken>())).ReturnsAsync(order);
    OrderRepo.Setup(r => r.GetTrackedWithStepsAsync(order.Id, It.IsAny<CancellationToken>())).ReturnsAsync(order);
    OrderRepo.Setup(r => r.GetWithStepsAsync(order.Id, It.IsAny<CancellationToken>())).ReturnsAsync(order);
    OrderRepo.Setup(r => r.GetWithAnswersAsync(order.Id, It.IsAny<CancellationToken>())).ReturnsAsync(order);
    OrderRepo.Setup(r => r.GetWithAnswersAndStepsAsync(order.Id, It.IsAny<CancellationToken>())).ReturnsAsync(order);
  }

  /// <summary>The same mocks behind a service provider, for the background services that create their own scopes.</summary>
  public ServiceProvider CreateServices() =>
    new ServiceCollection()
      .AddSingleton(OrderRepo.Object)
      .AddSingleton(IntegrationRepo.Object)
      .AddSingleton(Uow.Object)
      .AddSingleton(Publisher.Object)
      .AddSingleton(typeof(ILogger<>), typeof(NullLogger<>))
      .AddScoped<FlowService>()
      .AddScoped<OrderService>()
      .BuildServiceProvider();

  public static ConcurrencyConflictException Conflict() =>
    new("Changed by someone else", new Exception("inner"));
}
