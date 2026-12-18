using System.ComponentModel.DataAnnotations;

namespace Hms.Api.Dtos;

public class CreateUserRequest
{
    [Required]
    [EmailAddress]
    [StringLength(200)]
    public string Email { get; set; } = string.Empty;

    [Required]
    [StringLength(100, MinimumLength = 8)]
    public string Password { get; set; } = string.Empty;

    [Required]
    [StringLength(120)]
    public string FullName { get; set; } = string.Empty;

    [Required]
    [RegularExpression("Admin|Doctor|Receptionist|Nurse|Pharmacist|LabTechnician")]
    public string Role { get; set; } = string.Empty;
}
