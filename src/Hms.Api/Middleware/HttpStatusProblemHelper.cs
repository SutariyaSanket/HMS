namespace Hms.Api.Middleware;

public static class HttpStatusProblemHelper
{
    public static string TitleFor(int statusCode) => statusCode switch
    {
        400 => "Bad Request",
        401 => "Unauthorized",
        403 => "Forbidden",
        404 => "Not Found",
        405 => "Method Not Allowed",
        409 => "Conflict",
        429 => "Too Many Requests",
        _ => statusCode >= 500 ? "Internal Server Error" : "Error"
    };

    public static string CodeFor(int statusCode) => statusCode switch
    {
        400 => "VALIDATION_ERROR",
        401 => "UNAUTHORIZED",
        403 => "FORBIDDEN",
        404 => "NOT_FOUND",
        405 => "VALIDATION_ERROR",
        409 => "CONFLICT",
        429 => "RATE_LIMITED",
        _ => statusCode >= 500 ? "SERVER_ERROR" : "VALIDATION_ERROR"
    };

    public static string MessageFor(int statusCode) => statusCode switch
    {
        400 => "Invalid request.",
        401 => "Authentication is required.",
        403 => "You do not have access to this resource.",
        404 => "Resource not found.",
        405 => "Method not allowed.",
        409 => "Resource conflict.",
        429 => "Too many requests. Try again later.",
        _ => statusCode >= 500 ? "An unexpected error occurred." : "Request failed."
    };
}
