using Hms.Api.Dtos;
using MongoDB.Driver;

namespace Hms.Api.Middleware;

public class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;

    public ExceptionHandlingMiddleware(
        RequestDelegate next,
        ILogger<ExceptionHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (ApiException exception)
        {
            _logger.LogWarning(
                "Handled API error {Code} on {Method} {Path}",
                exception.Code,
                context.Request.Method,
                context.Request.Path);

            await WriteErrorAsync(context, exception.StatusCode, exception.Code, exception.Message);
        }
        catch (MongoWriteException exception)
            when (exception.WriteError?.Category == ServerErrorCategory.DuplicateKey)
        {
            _logger.LogWarning("Unique index conflict on {Path}", context.Request.Path);

            await WriteErrorAsync(context, 409, "CONFLICT", "Resource already exists.");
        }
        catch (Exception exception)
        {
            _logger.LogError(
                "Unhandled {ErrorType} on {Method} {Path}", exception.GetType().Name,
                context.Request.Method,
                context.Request.Path);

            await WriteErrorAsync(context, 500, "SERVER_ERROR", "An unexpected error occurred.");
        }
    }

    private static async Task WriteErrorAsync(
        HttpContext context,
        int statusCode,
        string code,
        string message)
    {
        if (context.Response.HasStarted)
        {
            return;
        }

        context.Response.Clear();
        context.Response.Headers.CacheControl = "no-store";
        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/problem+json";

        await context.Response.WriteAsJsonAsync(new ErrorResponse
        {
            Type = "about:blank",
            Title = HttpStatusProblemHelper.TitleFor(statusCode),
            Status = statusCode,
            Detail = message,
            Error = message,
            Code = code
        });
    }
}
