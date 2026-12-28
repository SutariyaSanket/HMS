using Hms.Api.Dtos;
using Hms.Api.Middleware;
using Hms.Api.Models;
using MongoDB.Bson;

namespace Hms.Api.Services;

public class MedicalRecordService
{
    private readonly IMedicalRecordRepository _records;
    private readonly IPrescriptionRepository _prescriptions;
    private readonly IAppointmentRepository _appointments;
    private readonly IPatientRepository _patients;
    private readonly IDoctorRepository _doctors;
    private readonly IUserRepository _users;
    private readonly SlotService _slotService;
    private readonly TimeProvider _timeProvider;

    public MedicalRecordService(
        IMedicalRecordRepository records,
        IPrescriptionRepository prescriptions,
        IAppointmentRepository appointments,
        IPatientRepository patients,
        IDoctorRepository doctors,
        IUserRepository users,
        SlotService slotService,
        TimeProvider timeProvider)
    {
        _records = records;
        _prescriptions = prescriptions;
        _appointments = appointments;
        _patients = patients;
        _doctors = doctors;
        _users = users;
        _slotService = slotService;
        _timeProvider = timeProvider;
    }

    public async Task<PagedResult<MedicalRecordDto>> ListRecordsAsync(
        CurrentUser current,
        string patientId,
        int page,
        int pageSize)
    {
        var patient = await EnsureCanReadPatientMedicalDataAsync(current, patientId);

        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, Paging.MaxPageSize);

        var total = await _records.CountByPatientAsync(patient.Id);
        var records = await _records.ListByPatientAsync(
            patient.Id,
            (page - 1) * pageSize,
            pageSize);

        var items = new List<MedicalRecordDto>();

        foreach (var record in records)
        {
            var dto = await ToRecordDtoAsync(record);
            if (current.Role == Roles.Patient) dto.Notes = string.Empty;
            items.Add(dto);
        }

        return new PagedResult<MedicalRecordDto>
        {
            Items = items,
            Total = total,
            Page = page,
            PageSize = pageSize
        };
    }

    public async Task<MedicalRecordDto> CreateRecordAsync(
        CurrentUser current,
        CreateMedicalRecordRequest request)
    {
        if (current.Role != Roles.Doctor)
        {
            throw ApiException.Forbidden("Only doctors can create medical records.");
        }

        if (string.IsNullOrWhiteSpace(request.AppointmentId)
            || !ObjectId.TryParse(request.AppointmentId, out _))
        {
            throw ApiException.NotFound("Appointment not found.");
        }

        var own = await GetOwnDoctorAsync(current);
        var appointment = await _appointments.FindByIdAsync(request.AppointmentId)
            ?? throw ApiException.NotFound("Appointment not found.");

        if (appointment.DoctorId != own.Id)
        {
            throw ApiException.Forbidden(
                "You can only create records for your own appointments.");
        }

        EnsureCanAddClinicalData(appointment);

        if (await _records.ExistsByAppointmentIdAsync(appointment.Id))
        {
            throw ApiException.Conflict("A record already exists for this appointment.");
        }

        var diagnosis = NormalizeRequired(request.Diagnosis, "Diagnosis is required.");

        var record = new MedicalRecord
        {
            PatientId = appointment.PatientId,
            DoctorId = own.Id,
            AppointmentId = appointment.Id,
            ChiefComplaint = request.ChiefComplaint?.Trim() ?? string.Empty,
            Diagnosis = diagnosis,
            Advice = request.Advice?.Trim() ?? string.Empty,
            FollowUpDate = request.FollowUpDate.HasValue
                ? EnsureUtc(request.FollowUpDate.Value)
                : null,
            Symptoms = request.Symptoms?.Trim() ?? string.Empty,
            Notes = request.Notes?.Trim() ?? string.Empty,
            VisitDate = request.VisitDate.HasValue
                ? EnsureUtc(request.VisitDate.Value)
                : appointment.StartTime
        };

        await _records.InsertAsync(record);

        return await ToRecordDtoAsync(record);
    }

    public async Task<PagedResult<PrescriptionDto>> ListPrescriptionsAsync(
        CurrentUser current,
        string patientId,
        int page,
        int pageSize)
    {
        var patient = await EnsureCanReadPatientMedicalDataAsync(current, patientId);

        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, Paging.MaxPageSize);

        var total = await _prescriptions.CountByPatientAsync(patient.Id);
        var prescriptions = await _prescriptions.ListByPatientAsync(
            patient.Id,
            (page - 1) * pageSize,
            pageSize);

        var items = new List<PrescriptionDto>();

        foreach (var prescription in prescriptions)
        {
            items.Add(await ToPrescriptionDtoAsync(prescription));
        }

        return new PagedResult<PrescriptionDto>
        {
            Items = items,
            Total = total,
            Page = page,
            PageSize = pageSize
        };
    }

    public async Task<PrescriptionDto> CreatePrescriptionAsync(
        CurrentUser current,
        CreatePrescriptionRequest request)
    {
        if (current.Role != Roles.Doctor)
        {
            throw ApiException.Forbidden("Only doctors can create prescriptions.");
        }

        if (request.Items is null || request.Items.Count == 0)
        {
            throw ApiException.Validation("At least one prescription item is required.");
        }

        var items = request.Items.Select(ToPrescriptionItem).ToList();

        if (string.IsNullOrWhiteSpace(request.MedicalRecordId)
            || !ObjectId.TryParse(request.MedicalRecordId, out _))
        {
            throw ApiException.NotFound("Medical record not found.");
        }

        var own = await GetOwnDoctorAsync(current);
        var record = await _records.FindByIdAsync(request.MedicalRecordId)
            ?? throw ApiException.NotFound("Medical record not found.");

        if (record.DoctorId != own.Id)
        {
            throw ApiException.Forbidden(
                "You can only create prescriptions for your own medical records.");
        }

        if (string.IsNullOrWhiteSpace(record.AppointmentId)
            || !ObjectId.TryParse(record.AppointmentId, out _))
        {
            throw ApiException.Conflict(
                "Prescriptions require a medical record linked to an appointment.");
        }

        var appointment = await _appointments.FindByIdAsync(record.AppointmentId)
            ?? throw ApiException.NotFound("Appointment not found.");

        if (appointment.DoctorId != own.Id)
        {
            throw ApiException.Forbidden(
                "You can only create prescriptions for your own appointments.");
        }

        EnsureCanAddClinicalData(appointment);

        var prescription = new Prescription
        {
            PatientId = record.PatientId,
            DoctorId = own.Id,
            MedicalRecordId = record.Id,
            Items = items
        };

        await _prescriptions.InsertAsync(prescription);

        return await ToPrescriptionDtoAsync(prescription);
    }

    private async Task<Patient> EnsureCanReadPatientMedicalDataAsync(
        CurrentUser current,
        string patientId)
    {
        if (current.Role == Roles.Receptionist)
        {
            throw ApiException.Forbidden(
                "Receptionists do not have access to medical records or prescriptions.");
        }

        if (current.Role != Roles.Admin
            && current.Role != Roles.Doctor
            && current.Role != Roles.Patient
            && current.Role != Roles.Nurse)
        {
            throw ApiException.Forbidden("You do not have access to medical data.");
        }

        if (!ObjectId.TryParse(patientId, out _))
        {
            throw ApiException.NotFound("Patient not found.");
        }

        if (current.Role == Roles.Patient)
        {
            var own = await GetOwnPatientAsync(current);

            if (own.Id != patientId)
            {
                throw ApiException.Forbidden(
                    "You can only access your own medical records and prescriptions.");
            }

            return own;
        }

        if (current.Role == Roles.Doctor)
        {
            var own = await GetOwnDoctorAsync(current);

            if (!await _appointments.HasScheduledOrCompletedAppointmentAsync(
                    own.Id,
                    patientId))
            {
                throw ApiException.Forbidden(
                    "You can only access medical data for patients with a scheduled or completed appointment.");
            }
        }

        return await _patients.FindByIdAsync(patientId)
            ?? throw ApiException.NotFound("Patient not found.");
    }

    private void EnsureCanAddClinicalData(Appointment appointment)
    {
        if (appointment.Consultation != null)
            throw ApiException.Conflict("Use the consultation draft or an attributable amendment.");
        if (appointment.Status == AppointmentStatuses.Completed)
        {
            return;
        }

        if (appointment.Status == AppointmentStatuses.Scheduled
            || appointment.Status == AppointmentStatuses.CheckedIn
            || appointment.Status == AppointmentStatuses.InConsultation)
        {
            var today = _slotService.GetClinicDate(_timeProvider.GetUtcNow().UtcDateTime);
            var appointmentDate = _slotService.GetClinicDate(appointment.StartTime);

            if (appointmentDate == today)
            {
                return;
            }
        }

        throw ApiException.Conflict(
            "Medical records and prescriptions can only be created for completed appointments or appointments scheduled today.");
    }

    private async Task<Patient> GetOwnPatientAsync(CurrentUser current)
    {
        if (string.IsNullOrWhiteSpace(current.UserId))
        {
            throw ApiException.Unauthorized("Authentication is required.");
        }

        return await _patients.FindByUserIdAsync(current.UserId)
            ?? throw ApiException.NotFound("Patient profile not found.");
    }

    private async Task<Doctor> GetOwnDoctorAsync(CurrentUser current)
    {
        if (string.IsNullOrWhiteSpace(current.UserId))
        {
            throw ApiException.Unauthorized("Authentication is required.");
        }

        return await _doctors.FindByUserIdAsync(current.UserId)
            ?? throw ApiException.NotFound("Doctor profile not found.");
    }

    private async Task<MedicalRecordDto> ToRecordDtoAsync(MedicalRecord record)
    {
        var patient = await _patients.FindByIdAsync(record.PatientId);
        var doctor = await _doctors.FindByIdAsync(record.DoctorId);
        var doctorUser = doctor is null
            ? null
            : await _users.FindByIdAsync(doctor.UserId);

        return new MedicalRecordDto
        {
            Id = record.Id,
            PatientId = record.PatientId,
            PatientName = patient?.FullName ?? string.Empty,
            DoctorId = record.DoctorId,
            DoctorName = doctorUser?.FullName ?? string.Empty,
            AppointmentId = record.AppointmentId,
            ChiefComplaint = record.ChiefComplaint,
            Diagnosis = record.Diagnosis,
            Advice = record.Advice,
            FollowUpDate = record.FollowUpDate,
            Symptoms = record.Symptoms,
            Notes = record.Notes,
            VisitDate = record.VisitDate,
            CreatedAt = record.CreatedAt
        };
    }

    private async Task<PrescriptionDto> ToPrescriptionDtoAsync(Prescription prescription)
    {
        var patient = await _patients.FindByIdAsync(prescription.PatientId);
        var doctor = await _doctors.FindByIdAsync(prescription.DoctorId);
        var doctorUser = doctor is null
            ? null
            : await _users.FindByIdAsync(doctor.UserId);

        return new PrescriptionDto
        {
            Id = prescription.Id,
            PatientId = prescription.PatientId,
            PatientName = patient?.FullName ?? string.Empty,
            DoctorId = prescription.DoctorId,
            DoctorName = doctorUser?.FullName ?? string.Empty,
            MedicalRecordId = prescription.MedicalRecordId,
            Items = prescription.Items.Select(item => new PrescriptionItemDto
            {
                MedicineName = item.MedicineName,
                Dosage = item.Dosage,
                Frequency = item.Frequency,
                DurationDays = item.DurationDays,
                Instructions = item.Instructions
            }).ToList(),
            CreatedAt = prescription.CreatedAt
        };
    }

    internal static PrescriptionItem ToPrescriptionItem(PrescriptionItemRequest item)
    {
        return new PrescriptionItem
        {
            MedicineName = NormalizeRequired(item.MedicineName, "Medicine name is required."),
            Dosage = item.Dosage?.Trim() ?? string.Empty,
            Frequency = item.Frequency?.Trim() ?? string.Empty,
            DurationDays = item.DurationDays < 1 || item.DurationDays > 365
                ? throw ApiException.Validation("Duration days must be between 1 and 365.")
                : item.DurationDays,
            Instructions = item.Instructions?.Trim() ?? string.Empty
        };
    }

    private static string NormalizeRequired(string? value, string message)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw ApiException.Validation(message);
        }

        return value.Trim();
    }

    private static DateTime EnsureUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };
}
