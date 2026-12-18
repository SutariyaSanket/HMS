using System.Text.Json;
using Hms.Api.Dtos;
using Hms.Api.Middleware;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;

namespace Hms.Api.Tests.Middleware;

public class ExceptionHandlingMiddlewareTests
{
    [Fact]
    public async Task InvokeAsync_MapsApiException_ToStandardErrorShape()
    {
        var context = CreateContext();

        var middleware = new ExceptionHandlingMiddleware(
            _ => throw ApiException.Conflict("Slot already booked."),
            NullLogger<ExceptionHandlingMiddleware>.Instance);

        await middleware.InvokeAsync(context);

        Assert.Equal(409, context.Response.StatusCode);
        Assert.StartsWith("application/json", context.Response.ContentType);

        var body = await ReadBodyAsync(context);
        Assert.Equal("Slot already booked.", body.Error);
        Assert.Equal("CONFLICT", body.Code);
    }

    [Fact]
    public async Task InvokeAsync_MapsUnknownException_ToServerErrorWithoutDetails()
    {
        var context = CreateContext();

        var middleware = new ExceptionHandlingMiddleware(
            _ => throw new InvalidOperationException("database password is hunter2"),
            NullLogger<ExceptionHandlingMiddleware>.Instance);

        await middleware.InvokeAsync(context);

        Assert.Equal(500, context.Response.StatusCode);

        var body = await ReadBodyAsync(context);
        Assert.Equal("An unexpected error occurred.", body.Error);
        Assert.Equal("SERVER_ERROR", body.Code);
        Assert.DoesNotContain("hunter2", body.Error);
    }

    private static DefaultHttpContext CreateContext()
    {
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        context.Request.Method = "GET";
        context.Request.Path = "/api/test";

        return context;
    }

    private static async Task<ErrorResponse> ReadBodyAsync(HttpContext context)
    {
        context.Response.Body.Position = 0;

        var result = await JsonSerializer.DeserializeAsync<ErrorResponse>(
            context.Response.Body,
            new JsonSerializerOptions(JsonSerializerDefaults.Web));

        Assert.NotNull(result);

        return result!;
    }
}
