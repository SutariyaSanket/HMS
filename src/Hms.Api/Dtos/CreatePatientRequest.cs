using System.ComponentModel.DataAnnotations;

namespace Hms.Api.Dtos;

public class CreatePatientRequest
{
    [Required]
    [StringLength(120)]
    public string FullName { get; set; } = string.Empty;

    [Required]
    public DateTime DateOfBirth { get; set; }

    [Required]
    [RegularExpression("Male|Female|Other")]
    public string Gender { get; set; } = string.Empty;

    [Required]
    [StringLength(20)]
    [Phone]
    public string Phone { get; set; } = string.Empty;

    [StringLength(300)]
    public string? Address { get; set; }

    [StringLength(5)]
    public string? BloodGroup { get; set; }

    [StringLength(200)]
    public string? Allergies { get; set; }

    public EmergencyContactDto? EmergencyContact { get; set; }
}

public sealed class ContactRequest
{
    [Required, Phone, StringLength(20)]
    public string Phone { get; set; } = "";

    [StringLength(300)]
    public string? Address { get; set; }

    public EmergencyContactDto? EmergencyContact { get; set; }
}
