using System.ComponentModel.DataAnnotations;

namespace Hms.Api.Dtos;

public class InvoiceItemDto
{
    public string Description { get; set; } = string.Empty;

    public int Quantity { get; set; }

    public decimal UnitPrice { get; set; }

    public decimal LineTotal { get; set; }
}

public class InvoiceDto
{
    public string Id { get; set; } = string.Empty;

    public string PatientId { get; set; } = string.Empty;

    public string PatientName { get; set; } = string.Empty;

    public string? AppointmentId { get; set; }

    public List<InvoiceItemDto> Items { get; set; } = new();

    public decimal Subtotal { get; set; }

    public decimal TaxPercent { get; set; }

    public decimal TaxAmount { get; set; }

    public decimal TotalAmount { get; set; }

    public string Status { get; set; } = string.Empty;

    public string? PaymentMethod { get; set; }

    public DateTime? PaidAt { get; set; }

    public DateTime CreatedAt { get; set; }
}

public class InvoiceItemRequest
{
    [Required]
    [StringLength(200)]
    public string Description { get; set; } = string.Empty;

    [Range(1, int.MaxValue)]
    public int Quantity { get; set; }

    [Range(typeof(decimal), "0", "79228162514264337593543950335")]
    public decimal UnitPrice { get; set; }
}

public class CreateInvoiceRequest
{
    [Required]
    public string PatientId { get; set; } = string.Empty;

    public string? AppointmentId { get; set; }

    [Required]
    [MinLength(1)]
    public List<InvoiceItemRequest> Items { get; set; } = new();

    [Range(typeof(decimal), "0", "100")]
    public decimal TaxPercent { get; set; }
}

public class UpdateInvoiceRequest : CreateInvoiceRequest
{
}

public class PayInvoiceRequest
{
    [Required]
    public string PaymentMethod { get; set; } = string.Empty;
}
