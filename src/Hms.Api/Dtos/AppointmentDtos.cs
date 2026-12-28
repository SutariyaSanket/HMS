using System.ComponentModel.DataAnnotations;

namespace Hms.Api.Dtos;

public class AppointmentDto
{
    public string? FollowUpOfId { get; set; }

    public string Id { get; set; } = string.Empty;

    public string PatientId { get; set; } = string.Empty;

    public string PatientName { get; set; } = string.Empty;

    public string PatientUhid { get; set; } = string.Empty;

    public string PatientPhone { get; set; } = string.Empty;

    public string DoctorId { get; set; } = string.Empty;

    public string DoctorName { get; set; } = string.Empty;

    public DateTime StartTime { get; set; }

    public DateTime EndTime { get; set; }

    public string Status { get; set; } = string.Empty;

    public string Type { get; set; } = string.Empty;

    public int TokenNumber { get; set; }

    public bool HasSignedSummary { get; set; }

    public string Reason { get; set; } = string.Empty;

    public string? CancelledReason { get; set; }

    public decimal Fee { get; set; }

    public string? PaymentMode { get; set; }

    public string PaymentStatus { get; set; } = string.Empty;

    public bool NeedsReschedule { get; set; }

    public VitalsDto? Vitals { get; set; }

    public DateTime? CheckedInAt { get; set; }

    public DateTime? CompletedAt { get; set; }
}

public class VitalsDto
{
    [StringLength(20)]
    public string? BloodPressure { get; set; }

    [Range(20, 250)]
    public int? Pulse { get; set; }

    [Range(30, 45)]
    public decimal? TemperatureC { get; set; }

    [Range(50, 100)]
    public int? SpO2 { get; set; }

    [Range(0.5, 400)]
    public decimal? WeightKg { get; set; }
}

public class CreateAppointmentRequest
{
    public string? FollowUpOfId { get; set; }

    public string? PatientId { get; set; }

    [Required]
    public string DoctorId { get; set; } = string.Empty;

    [Required]
    public DateTime StartTime { get; set; }

    [StringLength(500)]
    public string? Reason { get; set; }

    [StringLength(20)]
    public string? Type { get; set; }
}

public class RescheduleAppointmentRequest
{
    [Required]
    public DateTime StartTime { get; set; }
}

public class WalkInAppointmentRequest
{
    public string? PatientId { get; set; }

    [Required]
    public string DoctorId { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Reason { get; set; }

    [StringLength(20)]
    public string? Type { get; set; }
}

public class UpdateAppointmentStatusRequest
{
    [Required]
    public string Status { get; set; } = string.Empty;

    [StringLength(500)]
    public string? CancelledReason { get; set; }
}

public class AppointmentPaymentRequest
{
    [Required]
    [RegularExpression("Cash|UPI|Card|Insurance")]
    public string PaymentMode { get; set; } = string.Empty;
}
