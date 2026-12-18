namespace Hms.Api.Middleware;

public class ApiException : Exception
{
    public ApiException(int statusCode, string code, string message) : base(message)
    {
        StatusCode = statusCode;
        Code = code;
    }

    public int StatusCode { get; }

    public string Code { get; }

    public static ApiException Validation(string message) =>
        new(400, "VALIDATION_ERROR", message);

    public static ApiException Unauthorized(string message) =>
        new(401, "UNAUTHORIZED", message);

    public static ApiException Forbidden(string message) =>
        new(403, "FORBIDDEN", message);

    public static ApiException NotFound(string message) =>
        new(404, "NOT_FOUND", message);

    public static ApiException Conflict(string message) =>
        new(409, "CONFLICT", message);
}
