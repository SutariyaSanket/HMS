using MongoDB.Bson.Serialization.Attributes;

namespace Hms.Api.Models;

public class Holiday : BaseDocument
{
    [BsonElement("Date")]
    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime Date { get; set; }

    [BsonElement("Name")]
    public string Name { get; set; } = string.Empty;

    [BsonElement("AppliesTo")]
    public string AppliesTo { get; set; } = "All";

    [BsonElement("RecurringAnnual")]
    public bool RecurringAnnual { get; set; } = true;
}

public class SeedState : BaseDocument
{
    [BsonElement("Key")]
    public string Key { get; set; } = string.Empty;

    [BsonElement("Version")]
    public int Version { get; set; } = 1;
}
