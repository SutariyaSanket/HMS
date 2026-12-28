namespace Hms.Api.Models;

// Embedded with the appointment so signing and leaving the queue are atomic.
public sealed class Consultation
{
    public int Version { get; set; }
    public string ChiefComplaint { get; set; } = "";
    public string Findings { get; set; } = "";
    public string Diagnosis { get; set; } = "";
    public string Notes { get; set; } = "";
    public string Advice { get; set; } = "";
    public DateTime? FollowUpDate { get; set; }
    public List<PrescriptionItem> Items { get; set; } = [];
    public List<string> Investigations { get; set; } = [];
    public DateTime? SignedAt { get; set; }
    public string? SignedBy { get; set; }
    public List<Amendment> Amendments { get; set; } = [];
}

public sealed record Amendment(string Text, string AuthorId, DateTime CreatedAt);

public sealed class Investigation : BaseDocument
{
    public string PatientId { get; set; } = "";
    public string AppointmentId { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Result { get; set; }
    public string? ReleasedBy { get; set; }
    public DateTime? ReleasedAt { get; set; }
}
