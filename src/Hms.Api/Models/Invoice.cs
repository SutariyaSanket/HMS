using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace Hms.Api.Models;

public class Invoice : BaseDocument
{
    public int Revision { get; set; }
    [BsonIgnoreIfDefault] public bool PaymentSyncPending { get; set; }

    [BsonElement("PatientId")]
    public string PatientId { get; set; } = string.Empty;

    [BsonElement("AppointmentId")]
    [BsonIgnoreIfNull]
    public string? AppointmentId { get; set; }

    [BsonElement("Items")]
    public List<InvoiceItem> Items { get; set; } = new();

    [BsonElement("TaxPercent")]
    [BsonRepresentation(BsonType.Decimal128)]
    public decimal TaxPercent { get; set; }

    [BsonElement("TaxAmount")]
    [BsonRepresentation(BsonType.Decimal128)]
    public decimal TaxAmount { get; set; }

    [BsonElement("TotalAmount")]
    [BsonRepresentation(BsonType.Decimal128)]
    public decimal TotalAmount { get; set; }

    [BsonElement("Status")]
    public string Status { get; set; } = InvoiceStatuses.Unpaid;

    [BsonElement("PaymentMethod")]
    [BsonIgnoreIfNull]
    public string? PaymentMethod { get; set; }

    [BsonElement("PaidAt")]
    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    [BsonIgnoreIfNull]
    public DateTime? PaidAt { get; set; }
}

public class InvoiceItem
{
    [BsonElement("Description")]
    public string Description { get; set; } = string.Empty;

    [BsonElement("Quantity")]
    public int Quantity { get; set; } = 1;

    [BsonElement("UnitPrice")]
    [BsonRepresentation(BsonType.Decimal128)]
    public decimal UnitPrice { get; set; }
}
