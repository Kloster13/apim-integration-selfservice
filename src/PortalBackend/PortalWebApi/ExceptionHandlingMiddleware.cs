using Contracts.Exceptions;
using Services;

namespace PortalWebApi;

public class ExceptionHandlingMiddleware(RequestDelegate next)
{
  /// <summary>Runs the request and turns exceptions into a JSON error with a matching status code.</summary>
  /// <summary>Runs the request and turns exceptions into a JSON error with a matching status code.</summary>
  public async Task InvokeAsync(HttpContext context)
  {
    try
    {
      await next(context);
    }
    catch (ArgumentException e)
    {
      context.Response.StatusCode = 400;
      await context.Response.WriteAsJsonAsync(new { error = e.Message });
    }
    catch (FlowValidationException e)
    {
      context.Response.StatusCode = 400;
      await context.Response.WriteAsJsonAsync(new { error = e.Message, questionId = e.QuestionId });
    }
    catch (NotFoundException e)
    {
      context.Response.StatusCode = 404;
      await context.Response.WriteAsJsonAsync(new { error = e.Message });
    }
    catch (NotSupportedException e)
    {
      context.Response.StatusCode = StatusCodes.Status422UnprocessableEntity;
      await context.Response.WriteAsJsonAsync(new { error=e.Message });
    }
    catch (InvalidOperationException e)
    {
      context.Response.StatusCode = 500;
      await context.Response.WriteAsJsonAsync(new { error = e.Message });
    }
    catch (Exception)
    {
      context.Response.StatusCode = 500;
      await context.Response.WriteAsJsonAsync(new { error = "An unexpected error occurred" });
    }
  }
}
