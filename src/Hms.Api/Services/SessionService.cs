using System.Security.Claims;
using Hms.Api.Config;
using Hms.Api.Models;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace Hms.Api.Services;

public sealed class SessionService(IMongoDatabase database, IOptions<JwtSettings> settings)
{
    public async Task RevokeAsync(ClaimsPrincipal principal)
    {
        var id = principal.FindFirstValue("hms_session");
        if (id == null) return;
        var until = DateTime.UtcNow.AddMinutes(Math.Max(480, settings.Value.ExpiryMinutes) + 1);
        await database.GetCollection<RevokedSession>("revokedSessions")
            .ReplaceOneAsync(x => x.Id == id, new RevokedSession(id, until), new ReplaceOptions { IsUpsert = true });
    }
}
