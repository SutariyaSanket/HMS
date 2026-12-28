using System.Security.Claims;
using Hms.Api.Models;
using Hms.Api.Services;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using MongoDB.Driver;

namespace Hms.Api.Middleware;

// A request carrying Authorization must always use bearer authentication, even
// if there is also a portal cookie. Cookie writes need a separate CSRF proof.
public sealed class PortalAccessMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, IUserRepository users, IAntiforgery antiforgery,
        IMongoDatabase db)
    {
        var request = context.Request;
        var api = request.Path.StartsWithSegments("/api");
        var bearer = api && request.Headers.ContainsKey("Authorization");
        var write = !HttpMethods.IsGet(request.Method) && !HttpMethods.IsHead(request.Method)
            && !HttpMethods.IsOptions(request.Method);
        var endpoint = context.GetEndpoint();
        if (endpoint is null) { await next(context); return; }

        if (api || context.User.Identity?.IsAuthenticated == true)
            context.Response.Headers.CacheControl = "no-store";

        if (context.User.Identity?.IsAuthenticated == true)
        {
            var id = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
            var user = id is null ? null : await users.FindByIdAsync(id);
            var session = context.User.FindFirstValue("hms_session");
            if (user is null || !user.IsActive || !context.User.IsInRole(user.Role)
                || (context.User.FindFirstValue("hms_version") ?? "0") != user.SessionVersion.ToString()
                || (session != null && await db.GetCollection<RevokedSession>("revokedSessions")
                    .Find(x => x.Id == session).AnyAsync()))
            {
                if (!bearer) await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                context.User = new ClaimsPrincipal(new ClaimsIdentity());
            }
            else if (write && api && !bearer && endpoint.Metadata.GetMetadata<IAllowAnonymous>() is null
                && !await antiforgery.IsRequestValidAsync(context))
            {
                throw ApiException.Validation("Refresh the page and retry with a valid antiforgery token.");
            }
        }
        await next(context);
    }
}
