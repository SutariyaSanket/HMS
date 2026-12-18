using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace Hms.Api.Models;

public class Department : BaseDocument
{
    [BsonElement("Code")]
    public string Code { get; set; } = string.Empty;

    [BsonElement("Name")]
    public string Name { get; set; } = string.Empty;

    [BsonElement("Description")]
    public string Description { get; set; } = string.Empty;

    [BsonElement("Floor")]
    public string Floor { get; set; } = string.Empty;

    [BsonElement("Rooms")]
    public string Rooms { get; set; } = string.Empty;

    [BsonElement("Type")]
    public string Type { get; set; } = string.Empty;

    [BsonElement("HeadDoctorId")]
    [BsonIgnoreIfNull]
    public string? HeadDoctorId { get; set; }

    [BsonElement("ConsultationFee")]
    [BsonRepresentation(BsonType.Decimal128)]
    public decimal ConsultationFee { get; set; }

    [BsonElement("IsActive")]
    public bool IsActive { get; set; } = true;
}
