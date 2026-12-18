using System.ComponentModel.DataAnnotations;

namespace Hms.Api.Dtos;

public class DepartmentDto
{
    public string Id { get; set; } = string.Empty;

    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public string Floor { get; set; } = string.Empty;

    public string Rooms { get; set; } = string.Empty;

    public string Type { get; set; } = string.Empty;

    public string? HeadDoctorId { get; set; }

    public string? HeadDoctorName { get; set; }

    public decimal ConsultationFee { get; set; }

    public bool IsActive { get; set; } = true;
}

public class CreateDepartmentRequest
{
    [StringLength(20)]
    public string? Code { get; set; }

    [Required]
    [StringLength(120)]
    public string Name { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Description { get; set; }

    [StringLength(60)]
    public string? Floor { get; set; }

    [StringLength(120)]
    public string? Rooms { get; set; }

    [StringLength(40)]
    public string? Type { get; set; }

    [Range(typeof(decimal), "0", "10000000")]
    public decimal ConsultationFee { get; set; }
}

public class UpdateDepartmentRequest
{
    [StringLength(20)]
    public string? Code { get; set; }

    [Required]
    [StringLength(120)]
    public string Name { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Description { get; set; }

    [StringLength(60)]
    public string? Floor { get; set; }

    [StringLength(120)]
    public string? Rooms { get; set; }

    [StringLength(40)]
    public string? Type { get; set; }

    [Range(typeof(decimal), "0", "10000000")]
    public decimal ConsultationFee { get; set; }

    public bool IsActive { get; set; } = true;
}
