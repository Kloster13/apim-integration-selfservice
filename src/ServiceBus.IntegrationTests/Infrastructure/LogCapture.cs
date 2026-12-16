using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using Xunit.Abstractions;

namespace ServiceBus.IntegrationTests.Infrastructure;

public record LogEntry(
  string Category,
  LogLevel Level,
  string Message,
  IReadOnlyList<KeyValuePair<string, object?>> State,
  Exception? Exception);

/// <summary>
/// Keeps every log entry of the hosts under test, with its structured values, and writes it to the test output. The
/// tests read values the workers only log, such as the delivery count a retry happened on.
/// </summary>
public sealed class LogCapture(ITestOutputHelper output) : ILoggerProvider
{
  private readonly ConcurrentQueue<LogEntry> entries = new();

  public IReadOnlyList<LogEntry> Entries => entries.ToList();

  /// <summary>The values logged under <paramref name="name"/> (e.g. "Delivery") by loggers of category <typeparamref name="TCategory"/>.</summary>
  public IReadOnlyList<object?> Values<TCategory>(string name) => entries
    .Where(e => e.Category == typeof(TCategory).FullName)
    .SelectMany(e => e.State.Where(kv => kv.Key == name).Select(kv => kv.Value))
    .ToList();

  public ILogger CreateLogger(string categoryName) => new Logger(this, categoryName);

  public void Dispose()
  {
  }

  private void Add(LogEntry entry)
  {
    entries.Enqueue(entry);
    try
    {
      output.WriteLine($"[{entry.Level}] {entry.Category}: {entry.Message}" +
                       (entry.Exception is null ? "" : $" ({entry.Exception.GetType().Name}: {entry.Exception.Message})"));
    }
    catch (InvalidOperationException)
    {
      // The test has ended. A host that is still stopping may log a little longer.
    }
  }

  private sealed class Logger(LogCapture capture, string category) : ILogger
  {
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Information;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
      Func<TState, Exception?, string> formatter)
    {
      if (!IsEnabled(logLevel))
        return;

      var values = state as IReadOnlyList<KeyValuePair<string, object?>>
                   ?? Array.Empty<KeyValuePair<string, object?>>();
      capture.Add(new LogEntry(category, logLevel, formatter(state, exception), values, exception));
    }
  }
}
