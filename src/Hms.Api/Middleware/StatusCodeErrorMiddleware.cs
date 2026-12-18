using Hms.Api.Dtos;

namespace Hms.Api.Middleware;

public class StatusCodeErrorMiddleware
{
    private readonly RequestDelegate _next;

    public StatusCodeErrorMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        await _next(context);

        if (context.Response.HasStarted || context.Response.StatusCode < 400)
        {
            return;
        }

        var statusCode = context.Response.StatusCode;
        var code = HttpStatusProblemHelper.CodeFor(statusCode);
        var message = HttpStatusProblemHelper.MessageFor(statusCode);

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
