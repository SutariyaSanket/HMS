namespace Hms.Api.Models;

public class AuditEntry : BaseDocument
{
    public string ActorId { get; set; } = "";
    public string Action { get; set; } = "";
    public string Reference { get; set; } = "";
    public string Outcome { get; set; } = "";
}

public sealed record RevokedSession(string Id, DateTime ExpiresAt);
