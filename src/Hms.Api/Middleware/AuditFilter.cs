using System.Security.Claims;
using Hms.Api.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using MongoDB.Driver;

namespace Hms.Api.Middleware;

// Store only route/action and identifiers. Never persist forms, query strings,
// clinical fields, bearer tokens or response bodies in the audit stream.
public sealed class AuditFilter(IMongoDatabase db, ILogger<AuditFilter> logger) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var http = context.HttpContext;
        if (HttpMethods.IsGet(http.Request.Method))
        {
            await next();
            return;
        }

        var result = await next();
        var value = (result.Result as ObjectResult)?.Value;
        var reference = context.RouteData.Values["id"]?.ToString()
            ?? value?.GetType().GetProperty("Id")?.GetValue(value)?.ToString()
            ?? context.RouteData.Values["page"]?.ToString() ?? "";
        var status = result.Exception is ApiException error ? error.StatusCode :
            result.Exception != null ? 500 : (result.Result as ObjectResult)?.StatusCode ?? 200;
        var failed = result.Result is ViewResult { Model: ViewModels.RoleLoginViewModel { ErrorMessage: not null } };
        var entry = new AuditEntry
        {
            ActorId = http.Items["actorId"] as string ?? http.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "anonymous",
            Action = $"{context.RouteData.Values["controller"]}.{context.RouteData.Values["action"]}",
            Reference = MongoDB.Bson.ObjectId.TryParse(reference, out _) ? reference : "",
            Outcome = failed || status >= 400 ? "Rejected" : "Succeeded"
        };
        try { await db.GetCollection<AuditEntry>("audit").InsertOneAsync(entry); }
        catch (MongoException) { logger.LogError("Audit write failed for {Action}", entry.Action); }
    }
}
