using MongoDB.Bson.Serialization.Attributes;

namespace Hms.Api.Models;

public class DoctorSchedule : BaseDocument
{
    [BsonElement("DoctorId")]
    public string DoctorId { get; set; } = string.Empty;

    [BsonElement("DayOfWeek")]
    public int DayOfWeek { get; set; }

    [BsonElement("Sessions")]
    public List<ScheduleSession> Sessions { get; set; } = new();

    [BsonElement("IsOff")]
    public bool IsOff { get; set; }
}

public class ScheduleSession
{
    [BsonElement("Start")]
    public string Start { get; set; } = "09:00";

    [BsonElement("End")]
    public string End { get; set; } = "13:00";

    [BsonElement("SlotMinutes")]
    public int SlotMinutes { get; set; } = 20;

    [BsonElement("MaxPatients")]
    public int MaxPatients { get; set; }
}

public class DoctorLeave : BaseDocument
{
    [BsonElement("DoctorId")]
    public string DoctorId { get; set; } = string.Empty;

    [BsonElement("Date")]
    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime Date { get; set; }

    [BsonElement("Reason")]
    public string Reason { get; set; } = string.Empty;
}
