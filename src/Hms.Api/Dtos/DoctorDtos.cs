using System.ComponentModel.DataAnnotations;

namespace Hms.Api.Dtos;

public class DoctorDto
{
    public string Id { get; set; } = string.Empty;

    public string UserId { get; set; } = string.Empty;

    public string RegistrationNo { get; set; } = string.Empty;

    public string FullName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string Gender { get; set; } = string.Empty;

    public string DepartmentId { get; set; } = string.Empty;

    public string DepartmentCode { get; set; } = string.Empty;

    public string DepartmentName { get; set; } = string.Empty;

    public string Specialization { get; set; } = string.Empty;

    public string Qualification { get; set; } = string.Empty;

    public int ExperienceYears { get; set; }

    public string Phone { get; set; } = string.Empty;

    public string Room { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    public decimal ConsultationFee { get; set; }

    public List<AvailabilityDto> Availability { get; set; } = new();

    public int SlotMinutes { get; set; }
}

public class AvailabilityDto
{
    [Range(0, 6)]
    public int DayOfWeek { get; set; }

    [Required]
    [RegularExpression(@"^([01]\d|2[0-3]):[0-5]\d$")]
    public string StartTime { get; set; } = string.Empty;

    [Required]
    [RegularExpression(@"^([01]\d|2[0-3]):[0-5]\d$")]
    public string EndTime { get; set; } = string.Empty;
}

public class CreateDoctorRequest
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

    [StringLength(40)]
    public string? RegistrationNo { get; set; }

    [StringLength(20)]
    public string? Gender { get; set; }

    [Required]
    public string DepartmentId { get; set; } = string.Empty;

    [Required]
    [StringLength(120)]
    public string Specialization { get; set; } = string.Empty;

    [Required]
    [StringLength(200)]
    public string Qualification { get; set; } = string.Empty;

    [Range(0, 80)]
    public int ExperienceYears { get; set; }

    [StringLength(20)]
    public string? Phone { get; set; }

    [StringLength(30)]
    public string? Room { get; set; }

    [Range(typeof(decimal), "0", "10000000")]
    public decimal ConsultationFee { get; set; }

    [Range(10, 120)]
    public int SlotMinutes { get; set; } = 30;

    public List<AvailabilityDto> Availability { get; set; } = new();
}

public class UpdateDoctorRequest
{
    [StringLength(40)]
    public string? RegistrationNo { get; set; }

    [StringLength(120)]
    public string? FullName { get; set; }

    [StringLength(20)]
    public string? Gender { get; set; }

    [Required]
    public string DepartmentId { get; set; } = string.Empty;

    [Required]
    [StringLength(120)]
    public string Specialization { get; set; } = string.Empty;

    [Required]
    [StringLength(200)]
    public string Qualification { get; set; } = string.Empty;

    [Range(0, 80)]
    public int ExperienceYears { get; set; }

    [StringLength(20)]
    public string? Phone { get; set; }

    [StringLength(30)]
    public string? Room { get; set; }

    [Range(typeof(decimal), "0", "10000000")]
    public decimal ConsultationFee { get; set; }

    [Range(10, 120)]
    public int SlotMinutes { get; set; } = 30;

    public List<AvailabilityDto> Availability { get; set; } = new();

    public bool IsActive { get; set; } = true;
}

public class SlotDto
{
    public DateTime StartTime { get; set; }

    public DateTime EndTime { get; set; }

    public string Status { get; set; } = "Available";

    public string? Reason { get; set; }
}

public class DoctorScheduleDto
{
    [Range(0, 6)]
    public int DayOfWeek { get; set; }

    public bool IsOff { get; set; }

    public List<ScheduleSessionDto> Sessions { get; set; } = new();
}

public class ScheduleSessionDto
{
    [Required]
    [RegularExpression(@"^([01]\d|2[0-3]):[0-5]\d$")]
    public string Start { get; set; } = "09:00";

    [Required]
    [RegularExpression(@"^([01]\d|2[0-3]):[0-5]\d$")]
    public string End { get; set; } = "13:00";

    [Range(5, 120)]
    public int SlotMinutes { get; set; } = 20;

    [Range(1, 500)]
    public int MaxPatients { get; set; } = 20;
}

public class DoctorLeaveRequest
{
    [Required]
    public DateTime StartDate { get; set; }

    [Required]
    public DateTime EndDate { get; set; }

    [StringLength(300)]
    public string? Reason { get; set; }
}

public class HolidayDto
{
    public string Id { get; set; } = string.Empty;

    public string Date { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string AppliesTo { get; set; } = "All";

    public bool RecurringAnnual { get; set; } = true;
}

public class HolidayRequest
{
    [Required]
    [RegularExpression(@"^\d{4}-\d{2}-\d{2}$")]
    public string Date { get; set; } = string.Empty;

    [Required]
    [StringLength(120)]
    public string Name { get; set; } = string.Empty;

    [StringLength(20)]
    public string? AppliesTo { get; set; }

    public bool RecurringAnnual { get; set; } = true;
}
