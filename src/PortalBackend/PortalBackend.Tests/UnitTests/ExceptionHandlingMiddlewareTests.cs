using System.Text.Json;
using Contracts.Exceptions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using PortalWebApi;
using Services;

namespace PortalBackend.Tests.UnitTests;

public class ExceptionHandlingMiddlewareTests
{
  private static async Task<(int Status, JsonElement Body)> Run(Exception? thrown)
  {
    var context = new DefaultHttpContext
    {
      RequestServices = new ServiceCollection().BuildServiceProvider(),
      Response = { Body = new MemoryStream() }
    };
    var middleware = new ExceptionHandlingMiddleware(_ => thrown is null ? Task.CompletedTask : Task.FromException(thrown));

    await middleware.InvokeAsync(context);

    context.Response.Body.Position = 0;
    var text = await new StreamReader(context.Response.Body).ReadToEndAsync();
    var body = text.Length == 0 ? default : JsonDocument.Parse(text).RootElement;
    return (context.Response.StatusCode, body);
  }

  [Fact]
  public async Task NoException_LeavesTheResponseAlone()
  {
    var (status, body) = await Run(null);

    Assert.Equal(200, status);
    Assert.Equal(JsonValueKind.Undefined, body.ValueKind);
  }

  [Fact]
  public async Task ArgumentException_IsBadRequest()
  {
    var (status, body) = await Run(new ArgumentException("RequestedBy is required."));

    Assert.Equal(400, status);
    Assert.Equal("RequestedBy is required.", body.GetProperty("error").GetString());
  }

  [Fact]
  public async Task FlowValidationException_IsBadRequestWithTheQuestion()
  {
    var questionId = Guid.NewGuid();

    var (status, body) = await Run(new FlowValidationException("Must be a valid URL", questionId));

    Assert.Equal(400, status);
    Assert.Equal("Must be a valid URL", body.GetProperty("error").GetString());
    Assert.Equal(questionId, body.GetProperty("questionId").GetGuid());
  }

  [Fact]
  public async Task FlowValidationExceptionWithoutQuestion_HasNullQuestionId()
  {
    var (_, body) = await Run(new FlowValidationException("Flow is broken"));

    Assert.Equal(JsonValueKind.Null, body.GetProperty("questionId").ValueKind);
  }

  [Fact]
  public async Task NotFoundException_IsNotFound()
  {
    var (status, body) = await Run(new NotFoundException("Order not found"));

    Assert.Equal(404, status);
    Assert.Equal("Order not found", body.GetProperty("error").GetString());
  }

  [Fact]
  public async Task NotSupportedException_IsUnprocessableEntity()
  {
    var (status, _) = await Run(new NotSupportedException("No integration found for: REST API"));

    Assert.Equal(422, status);
  }

  [Fact]
  public async Task InvalidOperationException_IsServerError()
  {
    var (status, _) = await Run(new InvalidOperationException("Broken state"));

    Assert.Equal(500, status);
  }

  [Fact]
  public async Task OtherException_IsServerErrorWithoutItsMessage()
  {
    var (status, body) = await Run(new TimeoutException("Connection string Host=db;Password=secret"));

    Assert.Equal(500, status);
    var error = body.GetProperty("error").GetString();
    Assert.Equal("An unexpected error occurred", error);
    Assert.DoesNotContain("secret", error);
  }
}
