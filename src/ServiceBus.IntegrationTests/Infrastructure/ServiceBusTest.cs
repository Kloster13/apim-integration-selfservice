using Microsoft.Extensions.Hosting;
using Xunit.Abstractions;

namespace ServiceBus.IntegrationTests.Infrastructure;

/// <summary>
/// Base for the emulator tests. Before each test every subscription and dead-letter queue is drained. After it, the
/// hosts it started are stopped and disposed. Each test class needs <c>[Collection(ServiceBusCollection.Name)]</c> and
/// <c>[Trait("Category", "ServiceBusIntegration")]</c>.
/// </summary>
public abstract class ServiceBusTest(ServiceBusFixture bus, ITestOutputHelper output) : IAsyncLifetime
{
  private readonly List<TestHost> hosts = [];

  protected ServiceBusFixture Bus { get; } = bus;
  protected ITestOutputHelper Output { get; } = output;
  protected LogCapture Logs { get; } = new(output);

  public virtual Task InitializeAsync() => Bus.DrainAllAsync();

  public async Task DisposeAsync()
  {
    for (var i = hosts.Count - 1; i >= 0; i--)
      await hosts[i].DisposeAsync();
  }

  /// <summary>
  /// Builds and starts a host. Its consumer starts receiving shortly after; messages sent before that wait on the
  /// subscription. The host is stopped and disposed after the test.
  /// </summary>
  protected async Task<TestHost> StartAsync(HostApplicationBuilder builder)
  {
    var host = new TestHost(builder.Build());
    hosts.Add(host);
    await host.StartAsync();
    return host;
  }

  /// <summary>
  /// Waits, with a limit, until a host has logged a matching entry: for outcomes that publish nothing, such as an
  /// ignored update.
  /// </summary>
  protected async Task<LogEntry> WaitForLogAsync(Func<LogEntry, bool> match, TimeSpan? timeout = null)
  {
    var deadline = DateTimeOffset.UtcNow + (timeout ?? ServiceBusFixture.ArrivalTimeout);
    while (DateTimeOffset.UtcNow < deadline)
    {
      if (Logs.Entries.FirstOrDefault(match) is { } entry)
        return entry;
      await Task.Delay(100);
    }

    Assert.Fail("The expected log entry did not appear in time.");
    return null!;
  }
}
