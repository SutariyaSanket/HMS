using Hms.Api.Dtos;
using Hms.Api.Middleware;
using Hms.Api.Models;
using MongoDB.Bson;

namespace Hms.Api.Services;

public class PatientService
{
    private readonly IPatientRepository _repository;

    public PatientService(IPatientRepository repository)
    {
        _repository = repository;
    }

    public async Task<PagedResult<PatientDto>> ListAsync(
        CurrentUser current,
        int page,
        int pageSize,
        string? search)
    {
        if (!IsStaff(current.Role))
        {
            throw ApiException.Forbidden("You do not have access to patient records.");
        }

        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, Paging.MaxPageSize);

        var total = await _repository.CountAsync(search);
        var patients = await _repository.ListAsync(search, (page - 1) * pageSize, pageSize);

        return new PagedResult<PatientDto>
        {
            Items = patients.Select(ToDto).ToList(),
            Total = total,
            Page = page,
            PageSize = pageSize
        };
    }

    public async Task<PagedResult<PatientDto>> AssignedAsync(string doctorId, string? search, int page, int pageSize)
    {
        var (patients, total) = await _repository.AssignedAsync(doctorId, search, (page - 1) * pageSize, pageSize);
        return new PagedResult<PatientDto> { Items = patients.Select(ToDto).ToList(), Total = total, Page = page, PageSize = pageSize };
    }

    public async Task<PatientDto> ContactAsync(CurrentUser current, ContactRequest request)
    {
        var patient = await GetOwnPatientAsync(current);
        patient.Phone = request.Phone.Trim();
        patient.Address = request.Address?.Trim() ?? "";
        if (request.EmergencyContact != null) patient.EmergencyContact = ToEmergencyContact(request.EmergencyContact);
        await _repository.UpdateAsync(patient);
        return ToDto(patient);
    }

    public async Task<PatientDto> GetOwnAsync(CurrentUser current)
    {
        if (current.Role != Roles.Patient)
        {
            throw ApiException.Forbidden("Only patients can read their own profile.");
        }

        var patient = await GetOwnPatientAsync(current);

        return ToDto(patient);
    }

    public async Task<PatientDto> GetByIdAsync(CurrentUser current, string id)
    {
        EnsureValidId(id);

        if (current.Role == Roles.Patient)
        {
            var own = await GetOwnPatientAsync(current);

            if (own.Id != id)
            {
                throw ApiException.Forbidden("You can only access your own patient record.");
            }

            return ToDto(own);
        }

        if (!IsStaff(current.Role))
        {
            throw ApiException.Forbidden("You do not have access to patient records.");
        }

        var patient = await _repository.FindByIdAsync(id)
            ?? throw ApiException.NotFound("Patient not found.");

        return ToDto(patient);
    }

    public async Task<PatientDto> CreateAsync(CurrentUser current, CreatePatientRequest request)
    {
        if (current.Role != Roles.Admin && current.Role != Roles.Receptionist)
        {
            throw ApiException.Forbidden("Only administrators and receptionists can register patients.");
        }

        if (await _repository.PossibleDuplicateAsync(request.Phone.Trim(), NormalizeDateOfBirth(request.DateOfBirth)))
            throw ApiException.Conflict("Possible existing patient. Verify identity before registering.");
        var patient = new Patient
        {
            UserId = null,
            UHID = GenerateUhid(),
            FullName = request.FullName.Trim(),
            DateOfBirth = NormalizeDateOfBirth(request.DateOfBirth),
            Gender = request.Gender,
            Phone = request.Phone.Trim(),
            Address = request.Address?.Trim() ?? string.Empty,
            BloodGroup = string.IsNullOrWhiteSpace(request.BloodGroup) ? null : request.BloodGroup.Trim(),
            EmergencyContact = ToEmergencyContact(request.EmergencyContact),
            Allergies = string.IsNullOrWhiteSpace(request.Allergies) ? "None known" : request.Allergies.Trim(),
            RegisteredOn = DateTime.UtcNow
        };

        await _repository.InsertAsync(patient);

        return ToDto(patient);
    }

    public async Task<PatientDto?> FindByPhoneAsync(string phone)
    {
        if (string.IsNullOrWhiteSpace(phone))
        {
            return null;
        }

        var patient = await _repository.FindByPhoneAsync(phone.Trim());
        return patient is null ? null : ToDto(patient);
    }

    public async Task<PatientDto> UpdateAsync(CurrentUser current, string id, UpdatePatientRequest request)
    {
        EnsureValidId(id);

        if (current.Role == Roles.Doctor)
        {
            throw ApiException.Forbidden("Doctors cannot modify patient records.");
        }

        Patient patient;

        if (current.Role == Roles.Patient)
        {
            patient = await GetOwnPatientAsync(current);

            if (patient.Id != id)
            {
                throw ApiException.Forbidden("You can only update your own patient record.");
            }
        }
        else if (current.Role == Roles.Admin || current.Role == Roles.Receptionist)
        {
            patient = await _repository.FindByIdAsync(id)
                ?? throw ApiException.NotFound("Patient not found.");
        }
        else
        {
            throw ApiException.Forbidden("You do not have access to patient records.");
        }

        patient.FullName = request.FullName.Trim();
        patient.DateOfBirth = NormalizeDateOfBirth(request.DateOfBirth);
        patient.Gender = request.Gender;
        patient.Phone = request.Phone.Trim();
        patient.Address = request.Address?.Trim() ?? string.Empty;
        patient.BloodGroup = string.IsNullOrWhiteSpace(request.BloodGroup) ? null : request.BloodGroup.Trim();
        patient.EmergencyContact = ToEmergencyContact(request.EmergencyContact);
        patient.Allergies = string.IsNullOrWhiteSpace(request.Allergies) ? "None known" : request.Allergies.Trim();

        await _repository.UpdateAsync(patient);

        return ToDto(patient);
    }

    public async Task DeleteAsync(CurrentUser current, string id)
    {
        if (current.Role != Roles.Admin)
        {
            throw ApiException.Forbidden("Only administrators can delete patients.");
        }

        EnsureValidId(id);

        var deleted = await _repository.DeleteAsync(id);

        if (!deleted)
        {
            throw ApiException.NotFound("Patient not found.");
        }
    }

    public static PatientDto ToDto(Patient patient) => new()
    {
        Id = patient.Id,
        Uhid = string.IsNullOrWhiteSpace(patient.UHID) ? $"SNJ-{patient.Id}" : patient.UHID,
        UserId = patient.UserId,
        FullName = patient.FullName,
        DateOfBirth = patient.DateOfBirth,
        Gender = patient.Gender,
        Phone = patient.Phone,
        Address = patient.Address,
        BloodGroup = patient.BloodGroup,
        EmergencyContact = patient.EmergencyContact is null
            ? null
            : new EmergencyContactDto
            {
                Name = patient.EmergencyContact.Name,
                Phone = patient.EmergencyContact.Phone
            },
        Allergies = string.IsNullOrWhiteSpace(patient.Allergies) ? "None known" : patient.Allergies,
        RegisteredOn = patient.RegisteredOn == default ? patient.CreatedAt : patient.RegisteredOn
    };

    public static string GenerateUhid()
    {
        var year = DateTime.UtcNow.Year;
        var suffix = System.Security.Cryptography.RandomNumberGenerator.GetInt32(1000000);

        return $"SNJ-{year}-{suffix:D6}";
    }

    private async Task<Patient> GetOwnPatientAsync(CurrentUser current)
    {
        if (string.IsNullOrWhiteSpace(current.UserId))
        {
            throw ApiException.Unauthorized("Authentication is required.");
        }

        var patient = await _repository.FindByUserIdAsync(current.UserId);

        if (patient is null)
        {
            throw ApiException.NotFound("Patient profile not found.");
        }

        return patient;
    }

    private static bool IsStaff(string? role) =>
        role == Roles.Admin
        || role == Roles.Receptionist
        || role == Roles.Doctor
        || role == Roles.Nurse;

    private static void EnsureValidId(string id)
    {
        if (!ObjectId.TryParse(id, out _))
        {
            throw ApiException.NotFound("Patient not found.");
        }
    }

    internal static DateTime NormalizeDateOfBirth(DateTime value)
    {
        var date = DateTime.SpecifyKind(value.Date, DateTimeKind.Utc);

        if (date > DateTime.UtcNow.Date)
        {
            throw ApiException.Validation("Date of birth cannot be in the future.");
        }

        if (date < new DateTime(1900, 1, 1, 0, 0, 0, DateTimeKind.Utc))
        {
            throw ApiException.Validation("Date of birth is out of range.");
        }

        return date;
    }

    private static EmergencyContact? ToEmergencyContact(EmergencyContactDto? contact)
    {
        if (contact is null)
        {
            return null;
        }

        return new EmergencyContact
        {
            Name = contact.Name.Trim(),
            Phone = contact.Phone.Trim()
        };
    }
}
