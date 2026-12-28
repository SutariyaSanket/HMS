using System.ComponentModel.DataAnnotations;

namespace Hms.Api.Dtos;

public sealed class VerificationRequest
{
    public bool IdentityVerified { get; set; }
}

public class RegisterRequest
{
    [StringLength(64)]
    public string? RegistrationCode { get; set; }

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
    public DateTime DateOfBirth { get; set; }

    [Required]
    [RegularExpression("Male|Female|Other")]
    public string Gender { get; set; } = string.Empty;

    [Required]
    [StringLength(20), Phone]
    public string Phone { get; set; } = string.Empty;

    [StringLength(300)]
    public string? Address { get; set; }

    [StringLength(5)]
    public string? BloodGroup { get; set; }

    [StringLength(200)]
    public string? Allergies { get; set; }
}
