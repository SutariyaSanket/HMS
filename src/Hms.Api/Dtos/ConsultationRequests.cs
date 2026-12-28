using System.ComponentModel.DataAnnotations;

namespace Hms.Api.Dtos;

public class VersionRequest
{
    [Range(0, int.MaxValue)] public int Version { get; set; }
}

public sealed class ConsultationRequest : VersionRequest
{
    [StringLength(1000)] public string ChiefComplaint { get; set; } = "";
    [StringLength(4000)] public string Findings { get; set; } = "";
    [StringLength(2000)] public string Diagnosis { get; set; } = "";
    [StringLength(4000)] public string Notes { get; set; } = "";
    [StringLength(4000)] public string Advice { get; set; } = "";
    public DateTime? FollowUpDate { get; set; }
    [MaxLength(50)] public List<PrescriptionItemRequest> Items { get; set; } = [];
    [MaxLength(30)] public List<string> Investigations { get; set; } = [];
}

public sealed class AmendmentRequest : VersionRequest
{
    [Required, StringLength(2000)] public string Text { get; set; } = "";
}

public sealed class ReleaseRequest
{
    [Required, StringLength(8000)] public string Result { get; set; } = "";
}
