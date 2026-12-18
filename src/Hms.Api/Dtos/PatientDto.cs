namespace Hms.Api.Dtos;

public class PatientDto
{
    public string Id { get; set; } = string.Empty;

    public string Uhid { get; set; } = string.Empty;

    public string? UserId { get; set; }

    public string FullName { get; set; } = string.Empty;

    public DateTime DateOfBirth { get; set; }

    public string Gender { get; set; } = string.Empty;

    public string Phone { get; set; } = string.Empty;

    public string Address { get; set; } = string.Empty;

    public string? BloodGroup { get; set; }

    public EmergencyContactDto? EmergencyContact { get; set; }

    public string Allergies { get; set; } = "None known";

    public DateTime RegisteredOn { get; set; }
}
