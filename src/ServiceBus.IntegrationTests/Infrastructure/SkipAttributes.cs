namespace ServiceBus.IntegrationTests.Infrastructure;

/// <summary>A fact that is skipped, with the reason, when the Service Bus emulator is not running.</summary>
public sealed class ServiceBusFactAttribute : FactAttribute
{
  public ServiceBusFactAttribute()
  {
    if (TestEnvironment.ServiceBusUnavailableReason is { } reason)
      Skip = reason;
  }
}

/// <summary>A theory that is skipped, with the reason, when the Service Bus emulator is not running.</summary>
public sealed class ServiceBusTheoryAttribute : TheoryAttribute
{
  public ServiceBusTheoryAttribute()
  {
    if (TestEnvironment.ServiceBusUnavailableReason is { } reason)
      Skip = reason;
  }
}

/// <summary>A fact that is skipped, with the reason, when the emulator or Postgres is not running.</summary>
public sealed class ServiceBusDatabaseFactAttribute : FactAttribute
{
  public ServiceBusDatabaseFactAttribute()
  {
    if ((TestEnvironment.ServiceBusUnavailableReason ?? TestEnvironment.PostgresUnavailableReason) is { } reason)
      Skip = reason;
  }
}
