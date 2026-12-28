using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace Hms.Api.Models;

public class Appointment : BaseDocument
{
    public int Revision { get; set; }

    [BsonIgnoreIfNull] public DateTime? EarlierRequestedAt { get; set; }
    [BsonIgnoreIfNull] public DateTime? ReleasedSlotAt { get; set; }
    [BsonIgnoreIfNull] public string? ReleasedSlotKey { get; set; }
    [BsonIgnoreIfNull] public string? AcceptedSlotKey { get; set; }

    [BsonIgnoreIfNull] public string? FollowUpOfId { get; set; }
    [BsonIgnoreIfNull] public string? StatusChangedBy { get; set; }
    [BsonIgnoreIfNull] public string? TokenKey { get; set; }
    [BsonIgnoreIfNull] public Consultation? Consultation { get; set; }
    [BsonIgnoreIfDefault] public bool RefundPending { get; set; }
    [BsonIgnoreIfDefault] public bool PublicationPending { get; set; }

    [BsonElement("PatientId")]
    public string PatientId { get; set; } = string.Empty;

    [BsonElement("DoctorId")]
    public string DoctorId { get; set; } = string.Empty;

    [BsonElement("StartTime")]
    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime StartTime { get; set; }

    [BsonElement("EndTime")]
    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime EndTime { get; set; }

    [BsonElement("Status")]
    public string Status { get; set; } = AppointmentStatuses.Scheduled;

    [BsonElement("Type")]
    public string Type { get; set; } = AppointmentTypes.Online;

    [BsonElement("TokenNumber")]
    public int TokenNumber { get; set; }

    [BsonElement("Reason")]
    public string Reason { get; set; } = string.Empty;

    [BsonElement("CancelledReason")]
    [BsonIgnoreIfNull]
    public string? CancelledReason { get; set; }

    [BsonElement("Fee")]
    [BsonRepresentation(BsonType.Decimal128)]
    public decimal Fee { get; set; }

    [BsonElement("PaymentMode")]
    [BsonIgnoreIfNull]
    public string? PaymentMode { get; set; }

    [BsonElement("PaymentStatus")]
    public string PaymentStatus { get; set; } = PaymentStatuses.Pending;

    [BsonElement("CheckedInAt")]
    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    [BsonIgnoreIfNull]
    public DateTime? CheckedInAt { get; set; }

    [BsonElement("ConsultationStartedAt")]
    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    [BsonIgnoreIfNull]
    public DateTime? ConsultationStartedAt { get; set; }

    [BsonElement("CompletedAt")]
    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    [BsonIgnoreIfNull]
    public DateTime? CompletedAt { get; set; }

    [BsonElement("NeedsReschedule")]
    public bool NeedsReschedule { get; set; }

    [BsonElement("Vitals")]
    [BsonIgnoreIfNull]
    public Vitals? Vitals { get; set; }
}

public class Vitals
{
    [BsonElement("BloodPressure")]
    public string BloodPressure { get; set; } = string.Empty;

    [BsonElement("Pulse")]
    public int? Pulse { get; set; }

    [BsonElement("TemperatureC")]
    public decimal? TemperatureC { get; set; }

    [BsonElement("SpO2")]
    public int? SpO2 { get; set; }

    [BsonElement("WeightKg")]
    public decimal? WeightKg { get; set; }

    [BsonElement("RecordedAt")]
    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime RecordedAt { get; set; } = DateTime.UtcNow;
}
