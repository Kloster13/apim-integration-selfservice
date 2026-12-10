using Messaging.Contracts;
using Moq;

namespace PortalBackend.Tests.TestData;

public record PublishedMessage(string EventType, object? Payload, string? MessageId);

/// <summary>An <see cref="IOrderMessagePublisher"/> that records what is published. It can be told to fail.</summary>
public class PublisherSpy
{
  private readonly List<PublishedMessage> published = [];
  private readonly Lock gate = new();

  public Mock<IOrderMessagePublisher> Mock { get; } = new();
  public IOrderMessagePublisher Object => Mock.Object;

  /// <summary>Thrown instead of publishing when it returns an exception for the message.</summary>
  public Func<PublishedMessage, Exception?> FailWhen { get; set; } = _ => null;

  /// <summary>Called after every publish that succeeded.</summary>
  public Action<PublishedMessage>? OnPublished { get; set; }

  public IReadOnlyList<PublishedMessage> Published
  {
    get
    {
      lock (gate) return published.ToList();
    }
  }

  public PublisherSpy()
  {
    Mock.Setup(p => p.PublishAsync(It.IsAny<string>(), It.IsAny<It.IsAnyType>(), It.IsAny<string?>(),
        It.IsAny<IDictionary<string, object>?>(), It.IsAny<CancellationToken>()))
      .Returns(new InvocationFunc(invocation =>
      {
        var message = new PublishedMessage((string)invocation.Arguments[0], invocation.Arguments[1],
          (string?)invocation.Arguments[2]);
        if (FailWhen(message) is { } failure)
          return Task.FromException(failure);

        lock (gate) published.Add(message);
        OnPublished?.Invoke(message);
        return Task.CompletedTask;
      }));
  }

  public T Single<T>(string expectedEventType)
  {
    var message = Assert.Single(Published);
    Assert.Equal(expectedEventType, message.EventType);
    return Assert.IsType<T>(message.Payload);
  }
}
