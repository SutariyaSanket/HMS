using MongoDB.Bson.Serialization.Attributes;

namespace Hms.Api.Models;

public class Prescription : BaseDocument
{
    [BsonElement("PatientId")]
    public string PatientId { get; set; } = string.Empty;

    [BsonElement("DoctorId")]
    public string DoctorId { get; set; } = string.Empty;

    [BsonElement("MedicalRecordId")]
    public string MedicalRecordId { get; set; } = string.Empty;

    [BsonElement("Items")]
    public List<PrescriptionItem> Items { get; set; } = new();
}

public class PrescriptionItem
{
    [BsonElement("MedicineName")]
    public string MedicineName { get; set; } = string.Empty;

    [BsonElement("Dosage")]
    public string Dosage { get; set; } = string.Empty;

    [BsonElement("Frequency")]
    public string Frequency { get; set; } = string.Empty;

    [BsonElement("DurationDays")]
    public int DurationDays { get; set; }

    [BsonElement("Instructions")]
    public string Instructions { get; set; } = string.Empty;
}
