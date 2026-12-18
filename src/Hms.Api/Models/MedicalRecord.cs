using MongoDB.Bson.Serialization.Attributes;

namespace Hms.Api.Models;

public class MedicalRecord : BaseDocument
{
    [BsonElement("PatientId")]
    public string PatientId { get; set; } = string.Empty;

    [BsonElement("DoctorId")]
    public string DoctorId { get; set; } = string.Empty;

    [BsonElement("AppointmentId")]
    [BsonIgnoreIfNull]
    public string? AppointmentId { get; set; }

    [BsonElement("ChiefComplaint")]
    public string ChiefComplaint { get; set; } = string.Empty;

    [BsonElement("Diagnosis")]
    public string Diagnosis { get; set; } = string.Empty;

    [BsonElement("Advice")]
    public string Advice { get; set; } = string.Empty;

    [BsonElement("FollowUpDate")]
    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    [BsonIgnoreIfNull]
    public DateTime? FollowUpDate { get; set; }

    [BsonElement("Symptoms")]
    public string Symptoms { get; set; } = string.Empty;

    [BsonElement("Notes")]
    public string Notes { get; set; } = string.Empty;

    [BsonElement("VisitDate")]
    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime VisitDate { get; set; } = DateTime.UtcNow;
}
