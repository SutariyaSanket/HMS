using System.Globalization;
using Hms.Api.Dtos;
using Hms.Api.Middleware;
using Hms.Api.Models;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Hms.Api.Services;

public class AppointmentService
{
    private static readonly HashSet<string> KnownStatuses = new(StringComparer.Ordinal)
    {
        AppointmentStatuses.Scheduled,
        AppointmentStatuses.CheckedIn,
        AppointmentStatuses.InConsultation,
        AppointmentStatuses.Completed,
        AppointmentStatuses.Cancelled,
        AppointmentStatuses.NoShow,
        AppointmentStatuses.Rescheduled
    };

    private static readonly HashSet<string> KnownTypes = new(StringComparer.Ordinal)
    {
        AppointmentTypes.Online,
        AppointmentTypes.Phone,
        AppointmentTypes.WalkIn,
        AppointmentTypes.FollowUp,
        AppointmentTypes.Emergency
    };

    private static readonly HashSet<string> KnownPaymentModes = new(StringComparer.Ordinal)
    {
        PaymentModes.Cash,
        PaymentModes.Upi,
        PaymentModes.Card,
        PaymentModes.Insurance
    };

    private static readonly Dictionary<string, string[]> AllowedTransitions = new(StringComparer.Ordinal)
    {
        [AppointmentStatuses.Scheduled] = new[]
        {
            AppointmentStatuses.CheckedIn,
            AppointmentStatuses.Cancelled,
            AppointmentStatuses.NoShow,
            AppointmentStatuses.Completed
        },
        [AppointmentStatuses.CheckedIn] = new[]
        {
            AppointmentStatuses.InConsultation,
            AppointmentStatuses.Cancelled,
            AppointmentStatuses.NoShow
        },
        [AppointmentStatuses.InConsultation] = new[]
        {
            AppointmentStatuses.Completed,
            AppointmentStatuses.Cancelled
        },
        [AppointmentStatuses.Rescheduled] = new[]
        {
            AppointmentStatuses.Scheduled,
            AppointmentStatuses.Cancelled
        },
        [AppointmentStatuses.Completed] = Array.Empty<string>(),
        [AppointmentStatuses.Cancelled] = Array.Empty<string>(),
        [AppointmentStatuses.NoShow] = Array.Empty<string>()
    };

    private readonly IAppointmentRepository _appointments;
    private readonly IDoctorRepository _doctors;
    private readonly IPatientRepository _patients;
    private readonly IUserRepository _users;
    private readonly SlotService _slotService;
    private readonly TimeProvider _timeProvider;
    private readonly IHolidayRepository? _holidays;
    private readonly IDoctorScheduleRepository? _schedules;
    private readonly IDepartmentRepository? _departments;
    private readonly ILogger<AppointmentService>? _logger;
    private readonly VisitBilling? _billing;

    public AppointmentService(
        IAppointmentRepository appointments,
        IDoctorRepository doctors,
        IPatientRepository patients,
        IUserRepository users,
        SlotService slotService,
        TimeProvider timeProvider,
        IHolidayRepository? holidays = null,
        IDoctorScheduleRepository? schedules = null,
        IDepartmentRepository? departments = null,
        ILogger<AppointmentService>? logger = null,
        VisitBilling? billing = null)
    {
        _appointments = appointments;
        _doctors = doctors;
        _patients = patients;
        _users = users;
        _slotService = slotService;
        _timeProvider = timeProvider;
        _holidays = holidays;
        _schedules = schedules;
        _departments = departments;
        _logger = logger;
        _billing = billing;
    }

    public async Task<PagedResult<AppointmentDto>> ListAsync(
        CurrentUser current,
        string? doctorId,
        string? patientId,
        string? date,
        string? status,
        int page,
        int pageSize,
        string? search = null,
        bool? needsReschedule = null)
    {
        var scope = await ApplyScopeAsync(current, doctorId, patientId);

        DateTime? fromUtc = null;
        DateTime? toUtc = null;

        if (!string.IsNullOrWhiteSpace(date))
        {
            if (!DateOnly.TryParseExact(
                    date,
                    "yyyy-MM-dd",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out var parsedDate))
            {
                throw ApiException.Validation("A valid date in YYYY-MM-DD format is required.");
            }

            if (parsedDate.Year is < 1900 or > 9998) throw ApiException.Validation("Invalid date.");
            (fromUtc, toUtc) = _slotService.GetUtcDayRange(parsedDate);
        }

        if (!string.IsNullOrWhiteSpace(status) && !KnownStatuses.Contains(status))
        {
            throw ApiException.Validation(
                "Status must be Scheduled, CheckedIn, InConsultation, Completed, Cancelled, NoShow, or Rescheduled.");
        }

        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, Paging.MaxPageSize);

        var normalizedDoctorId = string.IsNullOrWhiteSpace(scope.DoctorId) ? null : scope.DoctorId;
        var normalizedPatientId = string.IsNullOrWhiteSpace(scope.PatientId) ? null : scope.PatientId;
        var normalizedStatus = string.IsNullOrWhiteSpace(status) ? null : status;

        long total;
        List<Appointment> appointments;
        if (needsReschedule.HasValue || !string.IsNullOrWhiteSpace(search))
        {
            search = search?.Trim();
            var matches = string.IsNullOrWhiteSpace(search) ? new List<Patient>() :
                await _patients.ListAsync(search, 0, int.MaxValue);
            (appointments, total) = await _appointments.SearchAsync(normalizedDoctorId, normalizedPatientId,
                fromUtc, toUtc, normalizedStatus, search, matches.Select(x => x.Id).ToList(),
                needsReschedule, (page - 1) * pageSize, pageSize);
        }
        else
        {
            total = await _appointments.CountAsync(normalizedDoctorId, normalizedPatientId, fromUtc, toUtc, normalizedStatus);
            appointments = await _appointments.ListAsync(normalizedDoctorId, normalizedPatientId, fromUtc, toUtc,
                normalizedStatus, (page - 1) * pageSize, pageSize);
        }
        var items = new List<AppointmentDto>();

        foreach (var appointment in appointments)
        {
            items.Add(await ToDtoAsync(appointment));
        }

        return new PagedResult<AppointmentDto>
        {
            Items = items,
            Total = total,
            Page = page,
            PageSize = pageSize
        };
    }

    public async Task<AppointmentDto> CreateWalkInAsync(
        CurrentUser current,
        WalkInAppointmentRequest request,
        string? emergencyArrivalId = null)
    {
        if (current.Role != Roles.Receptionist && current.Role != Roles.Admin)
        {
            throw ApiException.Forbidden(
                "Only receptionists and administrators can register walk-in appointments.");
        }

        var patient = await ResolveBookingPatientAsync(current, request.PatientId);
        var doctor = await GetDoctorForBookingAsync(request.DoctorId);

        if (!doctor.IsActive)
        {
            throw ApiException.Conflict("This doctor is not currently accepting patients.");
        }

        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var startUtc = EnsureUtc(now);
        var endUtc = startUtc.AddMinutes(SlotMinutes(doctor));
        var isEmergency = string.Equals(
            doctor.DepartmentCode,
            "EMR",
            StringComparison.OrdinalIgnoreCase);
        if (emergencyArrivalId != null && !isEmergency)
            throw ApiException.Validation("Select an active emergency department doctor.");
        var type = isEmergency
            ? AppointmentTypes.Emergency
            : NormalizeType(string.IsNullOrWhiteSpace(request.Type) ? AppointmentTypes.WalkIn : request.Type);

        if (!isEmergency)
        {
            var available = await _slotService.GetFreeSlotsAsync(doctor, _slotService.GetClinicDate(now));
            var slot = available.OrderBy(x => x.StartTime).FirstOrDefault()
                ?? throw ApiException.Conflict("No walk-in slots remain with this doctor today.");
            startUtc = slot.StartTime;
            endUtc = slot.EndTime;
        }
        await EnsurePatientAvailabilityAsync(patient.Id, doctor.Id, startUtc, endUtc, null);

        var token = await NextTokenAsync(doctor.Id, startUtc);
        var fee = ComputeFee(doctor.ConsultationFee, type);
        var appointment = new Appointment
        {
            PatientId = patient.Id,
            DoctorId = doctor.Id,
            StartTime = startUtc,
            EndTime = endUtc,
            Status = AppointmentStatuses.CheckedIn,
            Type = type,
            TokenNumber = token,
            TokenKey = $"{doctor.Id}:{_slotService.GetClinicDate(startUtc):yyyyMMdd}:{token}",
            StatusChangedBy = current.UserId,
            Reason = request.Reason?.Trim() ?? string.Empty,
            Fee = fee,
            PaymentStatus = PaymentStatuses.Pending,
            CheckedInAt = now
        };
        // An emergency request reserves its own Mongo id for a retryable arrival.
        if (emergencyArrivalId != null) appointment.Id = emergencyArrivalId;

        try
        {
            await _appointments.InsertAsync(appointment);
        }
        catch (MongoWriteException exception)
            when (exception.WriteError?.Category == ServerErrorCategory.DuplicateKey)
        {
            throw ApiException.Conflict("The doctor already has an appointment at this time.");
        }


        return await ToDtoAsync(appointment);
    }

    public async Task<AppointmentDto> GetByIdAsync(CurrentUser current, string id)
    {
        EnsureValidId(id);

        var appointment = await _appointments.FindByIdAsync(id)
            ?? throw ApiException.NotFound("Appointment not found.");

        await EnsureCanReadAsync(current, appointment);

        return await ToDtoAsync(appointment);
    }

    public async Task<List<AppointmentDto>> GetScheduleAsync(CurrentUser current)
    {
        if (current.Role != Roles.Doctor)
        {
            throw ApiException.Forbidden("Only doctors can view their schedule.");
        }

        var own = await GetOwnDoctorAsync(current);
        var today = _slotService.GetClinicDate(_timeProvider.GetUtcNow().UtcDateTime);
        var (fromUtc, _) = _slotService.GetUtcDayRange(today);

        var appointments = await _appointments.ListAsync(
            own.Id,
            patientId: null,
            fromUtc,
            toUtc: null,
            status: null,
            skip: 0,
            limit: 200);

        await ApplyNoShowRuleAsync(appointments, _timeProvider.GetUtcNow().UtcDateTime);

        var items = new List<AppointmentDto>();

        foreach (var appointment in appointments
                     .Where(appointment => appointment.Status != AppointmentStatuses.Cancelled))
        {
            items.Add(await ToDtoAsync(appointment));
        }

        return items.OrderBy(item => item.StartTime).ThenBy(item => item.TokenNumber).ToList();
    }

    public async Task<List<AppointmentDto>> GetQueueAsync(CurrentUser current)
    {
        if (current.Role != Roles.Doctor && current.Role != Roles.Nurse && current.Role != Roles.Admin)
        {
            throw ApiException.Forbidden("You do not have access to the patient queue.");
        }

        var today = _slotService.GetClinicDate(_timeProvider.GetUtcNow().UtcDateTime);
        var (fromUtc, toUtc) = _slotService.GetUtcDayRange(today);
        var appointments = await _appointments.ListAsync(
            current.Role == Roles.Doctor ? (await GetOwnDoctorAsync(current)).Id : null,
            null,
            fromUtc,
            toUtc,
            null,
            0,
            500);

        await ApplyNoShowRuleAsync(appointments, _timeProvider.GetUtcNow().UtcDateTime);

        var items = new List<AppointmentDto>();

        foreach (var appointment in appointments.Where(appointment =>
                     appointment.Status != AppointmentStatuses.Cancelled))
        {
            items.Add(await ToDtoAsync(appointment));
        }

        return items.OrderBy(item => item.TokenNumber).ThenBy(item => item.StartTime).ToList();
    }

    public async Task<AppointmentDto> CreateAsync(
        CurrentUser current,
        CreateAppointmentRequest request)
    {
        if (current.Role != Roles.Patient
            && current.Role != Roles.Receptionist
            && current.Role != Roles.Admin)
        {
            throw ApiException.Forbidden(
                "Only patients, receptionists, and administrators can book appointments.");
        }

        var patient = await ResolveBookingPatientAsync(current, request.PatientId);
        var doctor = await GetDoctorForBookingAsync(request.DoctorId);

        if (!doctor.IsActive)
        {
            throw ApiException.Conflict("This doctor is not currently accepting appointments.");
        }

        if (string.Equals(doctor.DepartmentCode, "EMR", StringComparison.OrdinalIgnoreCase))
        {
            throw ApiException.Conflict("Emergency department is walk-in only and does not accept bookings.");
        }

        if (request.StartTime == default)
        {
            throw ApiException.Validation("Start time is required.");
        }

        if (request.StartTime.Year is < 1900 or > 9998) throw ApiException.Validation("Invalid appointment date.");
        var startUtc = EnsureUtc(request.StartTime);
        var endUtc = _slotService.SlotEnd(doctor, startUtc);
        var now = _timeProvider.GetUtcNow().UtcDateTime;

        await EnsureBookableTimingAsync(doctor, startUtc, endUtc, now);
        await EnsureNoOverlapAsync(doctor.Id, startUtc, endUtc, excludeAppointmentId: null);
        await EnsurePatientAvailabilityAsync(patient.Id, doctor.Id, startUtc, endUtc, null);

        var type = NormalizeType(request.Type);
        if (!string.IsNullOrWhiteSpace(request.FollowUpOfId))
        {
            var previous = await _appointments.FindByIdAsync(request.FollowUpOfId);
            if (previous == null || previous.PatientId != patient.Id || previous.DoctorId != doctor.Id
                || previous.Status != AppointmentStatuses.Completed || previous.StartTime >= startUtc)
                throw ApiException.Validation("Choose a completed earlier visit with the same doctor and patient.");
            type = AppointmentTypes.FollowUp;
        }
        var token = await NextTokenAsync(doctor.Id, startUtc);
        var fee = ComputeFee(doctor.ConsultationFee, type);

        var appointment = new Appointment
        {
            PatientId = patient.Id,
            DoctorId = doctor.Id,
            StartTime = startUtc,
            EndTime = endUtc,
            Status = AppointmentStatuses.Scheduled,
            FollowUpOfId = NormalizeOptional(request.FollowUpOfId),
            Type = type,
            TokenNumber = token,
            TokenKey = $"{doctor.Id}:{_slotService.GetClinicDate(startUtc):yyyyMMdd}:{token}",
            StatusChangedBy = current.UserId,
            Reason = request.Reason?.Trim() ?? string.Empty,
            Fee = fee,
            PaymentStatus = PaymentStatuses.Pending
        };

        try
        {
            await _appointments.InsertAsync(appointment);
        }
        catch (MongoWriteException exception)
            when (exception.WriteError?.Category == ServerErrorCategory.DuplicateKey)
        {
            throw ApiException.Conflict(
                "The doctor already has an appointment at this time.");
        }


        return await ToDtoAsync(appointment);
    }

    public async Task<AppointmentDto> RescheduleAsync(
        CurrentUser current,
        string id,
        RescheduleAppointmentRequest request, EarlierOffer? offer = null)
    {
        if (current.Role != Roles.Receptionist
            && current.Role != Roles.Admin
            && current.Role != Roles.Patient)
        {
            throw ApiException.Forbidden(
                "Only patients, receptionists, and administrators can reschedule appointments.");
        }

        EnsureValidId(id);

        var appointment = await _appointments.FindByIdAsync(id)
            ?? throw ApiException.NotFound("Appointment not found.");

        if (current.Role == Roles.Patient)
        {
            var own = await GetOwnPatientAsync(current);

            if (appointment.PatientId != own.Id)
            {
                throw ApiException.Forbidden("You can only reschedule your own appointments.");
            }
        }

        if (appointment.Status != AppointmentStatuses.Scheduled
            && appointment.Status != AppointmentStatuses.Rescheduled
            && !(appointment.Status == AppointmentStatuses.CheckedIn && appointment.NeedsReschedule))
        {
            throw ApiException.Conflict("Only scheduled appointments can be rescheduled.");
        }

        if (request.StartTime == default)
        {
            throw ApiException.Validation("Start time is required.");
        }

        if (request.StartTime.Year is < 1900 or > 9998) throw ApiException.Validation("Invalid appointment date.");
        var startUtc = EnsureUtc(request.StartTime);
        var now = _timeProvider.GetUtcNow().UtcDateTime;

        if (appointment.StartTime <= now && !appointment.NeedsReschedule)
        {
            throw ApiException.Conflict("Past appointments cannot be rescheduled.");
        }

        var doctor = await GetDoctorForBookingAsync(appointment.DoctorId);
        var endUtc = _slotService.SlotEnd(doctor, startUtc);

        if (!doctor.IsActive) throw ApiException.Conflict("This doctor is unavailable.");
        await EnsureBookableTimingAsync(doctor, startUtc, endUtc, now, appointment.Id);
        await EnsureNoOverlapAsync(doctor.Id, startUtc, endUtc, appointment.Id);
        await EnsurePatientAvailabilityAsync(
            appointment.PatientId,
            doctor.Id,
            startUtc,
            endUtc,
            appointment.Id);

        var oldDate = _slotService.GetClinicDate(appointment.StartTime);
        var newDate = _slotService.GetClinicDate(startUtc);

        if (oldDate != newDate)
        {
            appointment.TokenNumber = await NextTokenAsync(doctor.Id, startUtc);
        }

        appointment.TokenKey = $"{doctor.Id}:{newDate:yyyyMMdd}:{appointment.TokenNumber}";
        appointment.StatusChangedBy = current.UserId;
        appointment.StartTime = startUtc;
        appointment.EndTime = endUtc;
        appointment.Status = AppointmentStatuses.Scheduled;
        appointment.NeedsReschedule = false;
        appointment.CheckedInAt = null;
        if (offer != null && (offer.ExpiresAt <= _timeProvider.GetUtcNow().UtcDateTime ||
            offer.Revision != appointment.Revision || offer.StartTime != startUtc))
            throw ApiException.Conflict("The offer has changed. Refresh your visit.");
        appointment.EarlierRequestedAt = null;
        appointment.AcceptedSlotKey = offer?.Key;

        try
        {
            await _appointments.UpdateAsync(appointment);
        }
        catch (MongoWriteException exception)
            when (exception.WriteError?.Category == ServerErrorCategory.DuplicateKey)
        {
            throw ApiException.Conflict(
                "The doctor already has an appointment at this time.");
        }

        _logger?.LogInformation(
            "Appointment rescheduled {AppointmentId} to {StartUtc}",
            appointment.Id,
            appointment.StartTime);

        return await ToDtoAsync(appointment);
    }

    public async Task<AppointmentDto> UpdateStatusAsync(
        CurrentUser current,
        string id,
        UpdateAppointmentStatusRequest request)
    {
        if (current.Role != Roles.Doctor
            && current.Role != Roles.Receptionist
            && current.Role != Roles.Admin
            && current.Role != Roles.Nurse)
        {
            throw ApiException.Forbidden(
                "Only clinical staff and administrators can change appointment status.");
        }

        EnsureValidId(id);

        var appointment = await _appointments.FindByIdAsync(id)
            ?? throw ApiException.NotFound("Appointment not found.");

        if (current.Role == Roles.Doctor)
        {
            var own = await GetOwnDoctorAsync(current);

            if (appointment.DoctorId != own.Id)
            {
                throw ApiException.Forbidden(
                    "You can only change the status of your own appointments.");
            }
        }

        if (current.Role == Roles.Nurse && request.Status != AppointmentStatuses.CheckedIn)
        {
            throw ApiException.Forbidden("Nurses can only check in appointments.");
        }

        var nextStatus = request.Status?.Trim() ?? string.Empty;
        var allowed = AllowedTransitions.TryGetValue(appointment.Status, out var targets)
            ? targets
            : Array.Empty<string>();

        if (!allowed.Contains(nextStatus, StringComparer.Ordinal))
        {
            throw ApiException.Conflict("Invalid appointment status transition.");
        }

        if (nextStatus == AppointmentStatuses.Cancelled)
        {
            EnsureCancellable(appointment, _timeProvider.GetUtcNow().UtcDateTime);
        }

        if (appointment.Consultation != null)
            throw ApiException.Conflict("Complete this visit by signing its consultation.");
        if (nextStatus == AppointmentStatuses.InConsultation)
        {
            if (appointment.NeedsReschedule) throw ApiException.Conflict("Review this booking before starting.");
            var (from, to) = _slotService.GetUtcDayRange(_slotService.GetClinicDate(appointment.StartTime));
            if (await _appointments.CountAsync(appointment.DoctorId, null, from, to, AppointmentStatuses.InConsultation) > 0)
                throw ApiException.Conflict("Finish the current consultation before starting another.");
        }
        appointment.StatusChangedBy = current.UserId;
        if (nextStatus == AppointmentStatuses.Cancelled)
            EarlierSlotService.Release(appointment, _timeProvider.GetUtcNow().UtcDateTime);
        ApplyStatus(appointment, nextStatus, request.CancelledReason);
        if (nextStatus == AppointmentStatuses.NoShow)
            appointment.CancelledReason = NormalizeOptional(request.CancelledReason) ?? "Did not attend";

        await _appointments.UpdateAsync(appointment);

        if (appointment.RefundPending && _billing != null) await _billing.RefundAsync(appointment);
        if (_billing != null && nextStatus == AppointmentStatuses.Completed) await _billing.EnsureAsync(appointment);
        _logger?.LogInformation(
            "Appointment {AppointmentId} status changed to {Status}",
            appointment.Id,
            nextStatus);

        return await ToDtoAsync(appointment);
    }

    public async Task<AppointmentDto> CheckInAsync(CurrentUser current, string id)
    {
        if (current.Role != Roles.Receptionist && current.Role != Roles.Nurse && current.Role != Roles.Admin)
        {
            throw ApiException.Forbidden("Only receptionists, nurses, and administrators can check in appointments.");
        }

        EnsureValidId(id);
        var appointment = await _appointments.FindByIdAsync(id)
            ?? throw ApiException.NotFound("Appointment not found.");

        if (appointment.Status is AppointmentStatuses.CheckedIn or AppointmentStatuses.InConsultation)
            return await ToDtoAsync(appointment);
        if (appointment.NeedsReschedule) throw ApiException.Conflict("Review and reschedule this visit before check-in.");
        if (_slotService.GetClinicDate(appointment.StartTime) > _slotService.GetClinicDate(_timeProvider.GetUtcNow().UtcDateTime))
            throw ApiException.Conflict("Check-in opens on the day of the visit.");
        appointment.StatusChangedBy = current.UserId;
        if (appointment.Status != AppointmentStatuses.Scheduled
            && appointment.Status != AppointmentStatuses.Rescheduled)
        {
            throw ApiException.Conflict("Only scheduled appointments can be checked in.");
        }

        var nowUtc = _timeProvider.GetUtcNow().UtcDateTime;

        if (appointment.Status == AppointmentStatuses.Scheduled
            && nowUtc > appointment.StartTime.AddMinutes(15))
        {
            appointment.Status = AppointmentStatuses.NoShow;
            appointment.CancelledReason = "Arrival more than 15 minutes late";
            appointment.UpdatedAt = nowUtc;
            await _appointments.UpdateAsync(appointment);
            throw ApiException.Conflict(
                "The patient did not arrive within 15 minutes of the slot. Appointment marked NoShow.");
        }

        appointment.Status = AppointmentStatuses.CheckedIn;
        appointment.CheckedInAt = DateTime.UnixEpoch.AddMilliseconds(_timeProvider.GetUtcNow().ToUnixTimeMilliseconds());
        await _appointments.UpdateAsync(appointment);

        _logger?.LogInformation("Appointment {AppointmentId} checked in", appointment.Id);

        return await ToDtoAsync(appointment);
    }

    public async Task<AppointmentDto> RecordVitalsAsync(CurrentUser current, string id, VitalsDto vitals)
    {
        if (current.Role != Roles.Nurse && current.Role != Roles.Doctor && current.Role != Roles.Admin)
        {
            throw ApiException.Forbidden("Only nurses, doctors, and administrators can record vitals.");
        }

        EnsureValidId(id);
        var appointment = await _appointments.FindByIdAsync(id)
            ?? throw ApiException.NotFound("Appointment not found.");

        await EnsureCanReadAsync(current, appointment);
        if (appointment.Status is AppointmentStatuses.Cancelled or AppointmentStatuses.NoShow)
        {
            throw ApiException.Conflict("Vitals cannot be recorded for a cancelled or no-show appointment.");
        }

        appointment.Vitals = new Vitals
        {
            BloodPressure = vitals.BloodPressure?.Trim() ?? string.Empty,
            Pulse = vitals.Pulse,
            TemperatureC = vitals.TemperatureC,
            SpO2 = vitals.SpO2,
            WeightKg = vitals.WeightKg,
            RecordedAt = _timeProvider.GetUtcNow().UtcDateTime
        };

        await _appointments.UpdateAsync(appointment);

        return await ToDtoAsync(appointment);
    }

    internal static IOrderedEnumerable<Appointment> WaitingOrder(IEnumerable<Appointment> visits) =>
        visits.Where(x => x.Status == AppointmentStatuses.CheckedIn && !x.NeedsReschedule)
            .OrderBy(x => x.TokenNumber).ThenBy(x => x.StartTime).ThenBy(x => x.Id);

    public async Task<AppointmentDto> CallNextAsync(CurrentUser current)
    {
        if (current.Role != Roles.Doctor)
        {
            throw ApiException.Forbidden("Only doctors can call the next patient.");
        }

        var own = await GetOwnDoctorAsync(current);
        var today = _slotService.GetClinicDate(_timeProvider.GetUtcNow().UtcDateTime);
        var (fromUtc, toUtc) = _slotService.GetUtcDayRange(today);
        const int batchSize = 500;
        var appointments = new List<Appointment>();
        while (true)
        {
            var batch = await _appointments.ListAsync(
                own.Id, null, fromUtc, toUtc, AppointmentStatuses.CheckedIn, appointments.Count, batchSize);
            appointments.AddRange(batch);
            if (batch.Count < batchSize) break;
        }

        var active = await _appointments.ListAsync(own.Id, null, fromUtc, toUtc, AppointmentStatuses.InConsultation, 0, 1);
        if (active?.FirstOrDefault() is { } existing) return await ToDtoAsync(existing);
        var next = WaitingOrder(appointments).FirstOrDefault();

        if (next is null)
        {
            throw ApiException.NotFound("No checked-in patients are waiting.");
        }

        next.StatusChangedBy = current.UserId;
        next.Status = AppointmentStatuses.InConsultation;
        next.ConsultationStartedAt = _timeProvider.GetUtcNow().UtcDateTime;
        await _appointments.UpdateAsync(next);

        _logger?.LogInformation("Appointment {AppointmentId} called into consultation", next.Id);

        return await ToDtoAsync(next);
    }

    public async Task<AppointmentDto> RecordPaymentAsync(
        CurrentUser current,
        string id,
        AppointmentPaymentRequest request)
    {
        if (current.Role != Roles.Receptionist && current.Role != Roles.Admin)
        {
            throw ApiException.Forbidden("Only receptionists and administrators can collect payment.");
        }

        EnsureValidId(id);
        var appointment = await _appointments.FindByIdAsync(id)
            ?? throw ApiException.NotFound("Appointment not found.");

        if (appointment.Status == AppointmentStatuses.Cancelled
            || appointment.Status == AppointmentStatuses.NoShow)
        {
            throw ApiException.Conflict("Payment cannot be collected for a cancelled or no-show appointment.");
        }

        var mode = request.PaymentMode?.Trim() ?? string.Empty;

        if (!KnownPaymentModes.Contains(mode))
        {
            throw ApiException.Validation("Payment mode must be Cash, UPI, Card, or Insurance.");
        }

        if (_billing == null) throw new InvalidOperationException("Visit billing is unavailable.");
        await _billing.PrepayAsync(appointment, mode);
        return await GetByIdAsync(current, id);
    }

    public async Task CancelAsync(CurrentUser current, string id, string? reason)
    {
        if (current.Role != Roles.Receptionist
            && current.Role != Roles.Admin
            && current.Role != Roles.Patient)
        {
            throw ApiException.Forbidden(
                "Only patients, receptionists, and administrators can cancel appointments.");
        }

        EnsureValidId(id);

        var appointment = await _appointments.FindByIdAsync(id)
            ?? throw ApiException.NotFound("Appointment not found.");

        if (current.Role == Roles.Patient)
        {
            var own = await GetOwnPatientAsync(current);

            if (appointment.PatientId != own.Id)
            {
                throw ApiException.Forbidden("You can only cancel your own appointments.");
            }
        }

        if (appointment.Status != AppointmentStatuses.Scheduled
            && appointment.Status != AppointmentStatuses.CheckedIn
            && appointment.Status != AppointmentStatuses.Rescheduled)
        {
            throw ApiException.Conflict("Only active appointments can be cancelled.");
        }

        EnsureCancellable(appointment, _timeProvider.GetUtcNow().UtcDateTime);

        appointment.StatusChangedBy = current.UserId;
        EarlierSlotService.Release(appointment, _timeProvider.GetUtcNow().UtcDateTime);
        appointment.Status = AppointmentStatuses.Cancelled;
        if (reason?.Length > 500) throw ApiException.Validation("Use at most 500 characters for the reason.");
        appointment.CancelledReason = NormalizeOptional(reason) ?? "Cancelled by " + current.Role;
        appointment.UpdatedAt = DateTime.UtcNow;

        if (appointment.PaymentStatus == PaymentStatuses.Paid)
        {
            appointment.PaymentStatus = PaymentStatuses.Refunded;
            appointment.RefundPending = true;
        }

        await _appointments.UpdateAsync(appointment);
        if (appointment.RefundPending && _billing != null) await _billing.RefundAsync(appointment);
    }

    private async Task EnsureBookableTimingAsync(
        Doctor doctor,
        DateTime startUtc,
        DateTime endUtc,
        DateTime now,
        string? exclude = null)
    {
        if (startUtc <= now || startUtc < now.AddMinutes(30))
        {
            throw ApiException.Conflict(
                "Appointments cannot be booked in the past or within the next 30 minutes.");
        }

        if (startUtc > now.AddDays(30))
        {
            throw ApiException.Conflict("Appointments can only be booked up to 30 days ahead.");
        }

        var date = _slotService.GetClinicDate(startUtc);

        if (_holidays is not null
            && !string.Equals(doctor.DepartmentCode, "EMR", StringComparison.OrdinalIgnoreCase))
        {
            if (await _holidays.IsHolidayAsync(date, doctor.DepartmentCode))
            {
                throw ApiException.Conflict(
                    "The clinic is closed for a holiday on this date.");
            }
        }

        if (_schedules is not null
            && !string.Equals(doctor.DepartmentCode, "EMR", StringComparison.OrdinalIgnoreCase))
        {
            if (await _schedules.IsOnLeaveAsync(doctor.Id, date))
            {
                throw ApiException.Conflict("The doctor is on leave on this date.");
            }

            var schedule = await _schedules.FindAsync(doctor.Id, (int)date.DayOfWeek);

            if (schedule is not null && schedule.IsOff)
            {
                throw ApiException.Conflict("The doctor is off on this day.");
            }
        }

        if (!_slotService.IsWithinAvailability(doctor, startUtc, endUtc))
        {
            throw ApiException.Conflict(
                "The requested time is outside the doctor's availability.");
        }

        if (_schedules is not null)
        {
            await EnsureSessionCapacityAsync(doctor, startUtc, endUtc, exclude);
        }
    }

    private async Task EnsureSessionCapacityAsync(Doctor doctor, DateTime startUtc, DateTime endUtc, string? exclude)
    {
        var date = _slotService.GetClinicDate(startUtc);
        var schedule = await _schedules!.FindAsync(doctor.Id, (int)date.DayOfWeek);

        if (schedule is null || schedule.IsOff)
        {
            return;
        }

        var (dayFromUtc, dayToUtc) = _slotService.GetUtcDayRange(date);
        var active = await _appointments.ListActiveForDoctorDayAsync(
            doctor.Id,
            dayFromUtc,
            dayToUtc);

        foreach (var session in schedule.Sessions)
        {
            if (session.MaxPatients <= 0)
            {
                continue;
            }

            var sessionStartUtc = dayFromUtc + TimeSpan.Parse(session.Start);
            var sessionEndUtc = dayFromUtc + TimeSpan.Parse(session.End);

            if (startUtc < sessionEndUtc && endUtc > sessionStartUtc)
            {
                var count = active.Count(appointment => appointment.Id != exclude &&
                    appointment.StartTime < sessionEndUtc
                    && appointment.EndTime > sessionStartUtc
                    && appointment.Status != AppointmentStatuses.Cancelled
                    && appointment.Status != AppointmentStatuses.NoShow
                    && appointment.Status != AppointmentStatuses.Rescheduled);

                if (count >= session.MaxPatients)
                {
                    throw ApiException.Conflict("This session is fully booked.");
                }
            }
        }
    }

    private async Task EnsurePatientAvailabilityAsync(
        string patientId,
        string doctorId,
        DateTime startUtc,
        DateTime endUtc,
        string? excludeAppointmentId)
    {
        var date = _slotService.GetClinicDate(startUtc);
        var (fromUtc, toUtc) = _slotService.GetUtcDayRange(date);
        var existing = await _appointments.GetByPatientAndRangeAsync(patientId, fromUtc, toUtc)
            ?? new List<Appointment>();
        var active = existing
            .Where(appointment =>
                appointment.Id != excludeAppointmentId
                && appointment.Status != AppointmentStatuses.Cancelled
                && appointment.Status != AppointmentStatuses.Rescheduled)
            .ToList();

        if (SlotService.OverlapsAny(active, startUtc, endUtc, excludeAppointmentId))
        {
            throw ApiException.Conflict(
                "The patient already has another active appointment at this time.");
        }

        if (active.Any(appointment => appointment.DoctorId == doctorId))
        {
            throw ApiException.Conflict(
                "The patient already has an appointment with this doctor on this date.");
        }
    }

    private async Task<int> NextTokenAsync(string doctorId, DateTime startUtc)
    {
        var date = _slotService.GetClinicDate(startUtc);
        var (fromUtc, toUtc) = _slotService.GetUtcDayRange(date);
        var maxToken = await _appointments.GetMaxTokenForDoctorDayAsync(doctorId, fromUtc, toUtc);

        return maxToken + 1;
    }

    private async Task ApplyNoShowRuleAsync(List<Appointment> appointments, DateTime nowUtc)
    {
        foreach (var appointment in appointments)
        {
            if (appointment.Status == AppointmentStatuses.Scheduled && !appointment.NeedsReschedule
                && nowUtc > appointment.StartTime.AddMinutes(15))
            {
                appointment.Status = AppointmentStatuses.NoShow;
                appointment.CancelledReason = "No arrival within 15 minutes";
                appointment.StatusChangedBy = "system";
                appointment.UpdatedAt = nowUtc;
                await _appointments.UpdateAsync(appointment);
                _logger?.LogInformation(
                    "Appointment {AppointmentId} automatically marked NoShow after 15 minutes.",
                    appointment.Id);
            }
        }
    }

    private static void EnsureCancellable(Appointment appointment, DateTime nowUtc)
    {
        if (appointment.StartTime - nowUtc < TimeSpan.FromHours(2))
        {
            throw ApiException.Conflict(
                "Appointments can only be cancelled up to 2 hours before the slot.");
        }
    }

    private static void ApplyStatus(Appointment appointment, string nextStatus, string? cancelledReason)
    {
        appointment.Status = nextStatus;
        appointment.UpdatedAt = DateTime.UtcNow;

        if (nextStatus == AppointmentStatuses.Cancelled)
        {
            appointment.CancelledReason = NormalizeOptional(cancelledReason) ?? "Cancelled by staff";

            if (appointment.PaymentStatus == PaymentStatuses.Paid)
            {
                appointment.PaymentStatus = PaymentStatuses.Refunded;
                appointment.RefundPending = true;
            }
        }

        if (nextStatus == AppointmentStatuses.CheckedIn)
        {
            appointment.CheckedInAt ??= DateTime.UtcNow;
        }

        if (nextStatus == AppointmentStatuses.InConsultation)
        {
            appointment.ConsultationStartedAt ??= DateTime.UtcNow;
        }

        if (nextStatus == AppointmentStatuses.Completed)
        {
            appointment.CompletedAt ??= DateTime.UtcNow;
        }
    }

    private async Task<(string? DoctorId, string? PatientId)> ApplyScopeAsync(
        CurrentUser current,
        string? doctorId,
        string? patientId)
    {
        if (current.Role == Roles.Patient)
        {
            var own = await GetOwnPatientAsync(current);

            if (!string.IsNullOrWhiteSpace(patientId) && patientId != own.Id)
            {
                throw ApiException.Forbidden("You can only access your own appointments.");
            }

            return (doctorId, own.Id);
        }

        if (current.Role == Roles.Doctor)
        {
            var own = await GetOwnDoctorAsync(current);

            if (!string.IsNullOrWhiteSpace(doctorId) && doctorId != own.Id)
            {
                throw ApiException.Forbidden("You can only access your own appointments.");
            }

            return (own.Id, patientId);
        }

        if (current.Role == Roles.Admin
            || current.Role == Roles.Receptionist
            || current.Role == Roles.Nurse)
        {
            return (doctorId, patientId);
        }

        throw ApiException.Forbidden("You do not have access to appointments.");
    }

    private async Task EnsureCanReadAsync(CurrentUser current, Appointment appointment)
    {
        if (current.Role == Roles.Admin || current.Role == Roles.Receptionist || current.Role == Roles.Nurse)
        {
            return;
        }

        if (current.Role == Roles.Patient)
        {
            var own = await GetOwnPatientAsync(current);

            if (appointment.PatientId != own.Id)
            {
                throw ApiException.Forbidden("You can only access your own appointments.");
            }

            return;
        }

        if (current.Role == Roles.Doctor)
        {
            var own = await GetOwnDoctorAsync(current);

            if (appointment.DoctorId != own.Id)
            {
                throw ApiException.Forbidden("You can only access your own appointments.");
            }

            return;
        }

        throw ApiException.Forbidden("You do not have access to appointments.");
    }

    private async Task<Patient> ResolveBookingPatientAsync(
        CurrentUser current,
        string? requestedPatientId)
    {
        if (current.Role == Roles.Patient)
        {
            var own = await GetOwnPatientAsync(current);

            if (!string.IsNullOrWhiteSpace(requestedPatientId)
                && requestedPatientId != own.Id)
            {
                throw ApiException.Forbidden("You can only book appointments for yourself.");
            }

            return own;
        }

        if (string.IsNullOrWhiteSpace(requestedPatientId)
            || !ObjectId.TryParse(requestedPatientId, out _))
        {
            throw ApiException.Validation("A valid patientId is required.");
        }

        return await _patients.FindByIdAsync(requestedPatientId)
            ?? throw ApiException.Validation("Patient not found.");
    }

    private async Task<Doctor> GetDoctorForBookingAsync(string doctorId)
    {
        if (string.IsNullOrWhiteSpace(doctorId) || !ObjectId.TryParse(doctorId, out _))
        {
            throw ApiException.Validation("A valid doctorId is required.");
        }

        var doctor = await _doctors.FindByIdAsync(doctorId)
            ?? throw ApiException.Validation("Doctor not found.");
        if (_departments != null && !string.IsNullOrEmpty(doctor.DepartmentId) &&
            await _departments.FindByIdAsync(doctor.DepartmentId) is { IsActive: false })
            throw ApiException.Conflict("The department is not accepting bookings.");
        return doctor;
    }

    private async Task EnsureNoOverlapAsync(
        string doctorId,
        DateTime startUtc,
        DateTime endUtc,
        string? excludeAppointmentId)
    {
        var existing = await _appointments.GetByDoctorAndRangeAsync(
            doctorId,
            startUtc.AddDays(-1),
            endUtc.AddDays(1));

        if (SlotService.OverlapsAny(existing, startUtc, endUtc, excludeAppointmentId))
        {
            throw ApiException.Conflict(
                "The doctor already has an overlapping appointment.");
        }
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

    private async Task<AppointmentDto> ToDtoAsync(Appointment appointment)
    {
        var patient = await _patients.FindByIdAsync(appointment.PatientId);
        var doctor = await _doctors.FindByIdAsync(appointment.DoctorId);
        var doctorUser = doctor is null
            ? null
            : await _users.FindByIdAsync(doctor.UserId);

        return new AppointmentDto
        {
            Id = appointment.Id,
            FollowUpOfId = appointment.FollowUpOfId,
            PatientId = appointment.PatientId,
            PatientName = patient?.FullName ?? string.Empty,
            PatientUhid = patient?.UHID ?? string.Empty,
            PatientPhone = patient?.Phone ?? string.Empty,
            DoctorId = appointment.DoctorId,
            DoctorName = doctorUser?.FullName ?? doctor?.FullName ?? string.Empty,
            StartTime = appointment.StartTime,
            EndTime = appointment.EndTime,
            Status = appointment.Status,
            Type = appointment.Type,
            TokenNumber = appointment.TokenNumber,
            HasSignedSummary = appointment.Consultation?.SignedAt != null,
            Reason = appointment.Reason,
            CancelledReason = appointment.CancelledReason,
            Fee = appointment.Fee,
            PaymentMode = appointment.PaymentMode,
            PaymentStatus = appointment.PaymentStatus,
            NeedsReschedule = appointment.NeedsReschedule,
            CheckedInAt = appointment.CheckedInAt,
            CompletedAt = appointment.CompletedAt,
            Vitals = appointment.Vitals is null
                ? null
                : new VitalsDto
                {
                    BloodPressure = appointment.Vitals.BloodPressure,
                    Pulse = appointment.Vitals.Pulse,
                    TemperatureC = appointment.Vitals.TemperatureC,
                    SpO2 = appointment.Vitals.SpO2,
                    WeightKg = appointment.Vitals.WeightKg
                }
        };
    }

    private static string NormalizeType(string? type)
    {
        if (string.IsNullOrWhiteSpace(type))
        {
            return AppointmentTypes.Online;
        }

        var normalized = type.Trim();

        if (!KnownTypes.Contains(normalized))
        {
            throw ApiException.Validation(
                "Appointment type must be Online, Phone, WalkIn, FollowUp, or Emergency.");
        }

        return normalized;
    }

    private static decimal ComputeFee(decimal baseFee, string type) =>
        type == AppointmentTypes.FollowUp
            ? Math.Round(baseFee * 0.5m, 2, MidpointRounding.AwayFromZero)
            : baseFee;

    private static int SlotMinutes(Doctor doctor) =>
        Math.Clamp(doctor.SlotMinutes, 10, 120);

    private static DateTime EnsureUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static void EnsureValidId(string id)
    {
        if (!ObjectId.TryParse(id, out _))
        {
            throw ApiException.NotFound("Appointment not found.");
        }
    }
}
