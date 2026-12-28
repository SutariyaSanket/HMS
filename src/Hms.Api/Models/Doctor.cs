using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace Hms.Api.Models;

public class Doctor : BaseDocument
{
    [BsonElement("UserId")]
    public string UserId { get; set; } = string.Empty;

    [BsonElement("RegistrationNo")]
    public string RegistrationNo { get; set; } = string.Empty;

    [BsonElement("FullName")]
    public string FullName { get; set; } = string.Empty;

    [BsonElement("Gender")]
    public string Gender { get; set; } = string.Empty;

    [BsonElement("DepartmentId")]
    public string DepartmentId { get; set; } = string.Empty;

    [BsonElement("DepartmentCode")]
    public string DepartmentCode { get; set; } = string.Empty;

    [BsonElement("ExperienceYears")]
    public int ExperienceYears { get; set; }

    [BsonElement("Phone")]
    public string Phone { get; set; } = string.Empty;

    [BsonElement("Email")]
    public string Email { get; set; } = string.Empty;

    [BsonElement("Room")]
    public string Room { get; set; } = string.Empty;

    [BsonElement("IsActive")]
    public bool IsActive { get; set; } = true;

    [BsonElement("Specialization")]
    public string Specialization { get; set; } = string.Empty;

    [BsonElement("Qualification")]
    public string Qualification { get; set; } = string.Empty;

    [BsonElement("ConsultationFee")]
    [BsonRepresentation(BsonType.Decimal128)]
    public decimal ConsultationFee { get; set; }

    [BsonElement("Availability")]
    public List<AvailabilitySlot> Availability { get; set; } = new();

    [BsonElement("SlotMinutes")]
    public int SlotMinutes { get; set; } = 30;
}

public class AvailabilitySlot
{
    [BsonIgnoreIfNull]
    public int? SlotMinutes { get; set; }

    [BsonElement("DayOfWeek")]
    public int DayOfWeek { get; set; }

    [BsonElement("StartTime")]
    public string StartTime { get; set; } = "09:00";

    [BsonElement("EndTime")]
    public string EndTime { get; set; } = "17:00";
}
