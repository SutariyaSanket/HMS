using System.ComponentModel.DataAnnotations;

namespace Hms.Api.Dtos;

public class MedicalRecordDto
{
    public string Id { get; set; } = string.Empty;

    public string PatientId { get; set; } = string.Empty;

    public string PatientName { get; set; } = string.Empty;

    public string DoctorId { get; set; } = string.Empty;

    public string DoctorName { get; set; } = string.Empty;

    public string? AppointmentId { get; set; }

    public string ChiefComplaint { get; set; } = string.Empty;

    public string Diagnosis { get; set; } = string.Empty;

    public string Advice { get; set; } = string.Empty;

    public DateTime? FollowUpDate { get; set; }

    public string Symptoms { get; set; } = string.Empty;

    public string Notes { get; set; } = string.Empty;

    public DateTime VisitDate { get; set; }

    public DateTime CreatedAt { get; set; }
}

public class CreateMedicalRecordRequest
{
    [Required]
    public string AppointmentId { get; set; } = string.Empty;

    [Required]
    [StringLength(2000)]
    public string Diagnosis { get; set; } = string.Empty;

    [StringLength(2000)]
    public string? ChiefComplaint { get; set; }

    [StringLength(2000)]
    public string? Advice { get; set; }

    public DateTime? FollowUpDate { get; set; }

    [StringLength(4000)]
    public string? Symptoms { get; set; }

    [StringLength(4000)]
    public string? Notes { get; set; }

    public DateTime? VisitDate { get; set; }
}

public class PrescriptionItemDto
{
    public string MedicineName { get; set; } = string.Empty;

    public string Dosage { get; set; } = string.Empty;

    public string Frequency { get; set; } = string.Empty;

    public int DurationDays { get; set; }

    public string Instructions { get; set; } = string.Empty;
}

public class PrescriptionDto
{
    public string Id { get; set; } = string.Empty;

    public string PatientId { get; set; } = string.Empty;

    public string PatientName { get; set; } = string.Empty;

    public string DoctorId { get; set; } = string.Empty;

    public string DoctorName { get; set; } = string.Empty;

    public string MedicalRecordId { get; set; } = string.Empty;

    public List<PrescriptionItemDto> Items { get; set; } = new();

    public DateTime CreatedAt { get; set; }
}

public class PrescriptionItemRequest
{
    [Required]
    [StringLength(200)]
    public string MedicineName { get; set; } = string.Empty;

    [StringLength(100)]
    public string? Dosage { get; set; }

    [StringLength(100)]
    public string? Frequency { get; set; }

    [Range(1, 365)]
    public int DurationDays { get; set; }

    [StringLength(500)]
    public string? Instructions { get; set; }
}

public class CreatePrescriptionRequest
{
    [Required]
    public string MedicalRecordId { get; set; } = string.Empty;

    [Required]
    [MinLength(1)]
    public List<PrescriptionItemRequest> Items { get; set; } = new();
}
