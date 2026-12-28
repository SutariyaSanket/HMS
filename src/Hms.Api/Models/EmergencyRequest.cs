namespace Hms.Api.Models;

public sealed class EmergencyRequest : BaseDocument
{
    public required string CreatedBy { get; init; }
    public required string RequestKey { get; init; }
    public required string Source { get; init; }
    public string? PatientId { get; set; }
    public required string Callback { get; init; }
    public required string Reason { get; init; }
    public string? AppointmentId { get; set; }
    public List<EmergencyChange> History { get; init; } = [];

    public bool Has(string action) => History.Any(change => change.Action == action);

    public void Record(string action, string actor, DateTime now)
    {
        UpdatedAt = now;
        History.Add(new EmergencyChange(action, actor, now));
    }
}

public sealed record EmergencyChange(string Action, string ActorId, DateTime At);
