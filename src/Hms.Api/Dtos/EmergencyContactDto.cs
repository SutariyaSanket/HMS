using System.ComponentModel.DataAnnotations;

namespace Hms.Api.Dtos;

public class EmergencyContactDto
{
    [Required]
    [StringLength(120)]
    public string Name { get; set; } = string.Empty;

    [Required]
    [StringLength(20)]
    [Phone]
    public string Phone { get; set; } = string.Empty;
}
