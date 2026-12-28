using MongoDB.Bson.Serialization.Attributes;

namespace Hms.Api.Models;

public class Patient : BaseDocument
{
    [BsonIgnoreIfNull] public string? LinkDigest { get; set; }
    [BsonIgnoreIfNull] public DateTime? LinkExpiresAt { get; set; }

    [BsonElement("UserId")]
    [BsonIgnoreIfNull]
    public string? UserId { get; set; }

    [BsonElement("UHID")]
    public string UHID { get; set; } = string.Empty;

    [BsonElement("FullName")]
    public string FullName { get; set; } = string.Empty;

    [BsonElement("DateOfBirth")]
    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime DateOfBirth { get; set; }

    [BsonElement("Gender")]
    public string Gender { get; set; } = string.Empty;

    [BsonElement("Phone")]
    public string Phone { get; set; } = string.Empty;

    [BsonElement("Address")]
    public string Address { get; set; } = string.Empty;

    [BsonElement("BloodGroup")]
    [BsonIgnoreIfNull]
    public string? BloodGroup { get; set; }

    [BsonElement("EmergencyContact")]
    [BsonIgnoreIfNull]
    public EmergencyContact? EmergencyContact { get; set; }

    [BsonElement("Allergies")]
    public string Allergies { get; set; } = "None known";

    [BsonElement("RegisteredOn")]
    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime RegisteredOn { get; set; } = DateTime.UtcNow;
}

public class EmergencyContact
{
    [BsonElement("Name")]
    public string Name { get; set; } = string.Empty;

    [BsonElement("Phone")]
    public string Phone { get; set; } = string.Empty;
}
