using Hms.Api.Config;
using Hms.Api.Dtos;
using Hms.Api.Middleware;
using Hms.Api.Models;
using Hms.Api.Services;
using Microsoft.Extensions.Options;
using Moq;

namespace Hms.Api.Tests.Services;

public class MedicalRecordServiceTests
{
    private const string AppointmentId = "64b7f9c2a1b2c3d4e5f60401";
    private const string PatientId = "64b7f9c2a1b2c3d4e5f60101";
    private const string OtherPatientId = "64b7f9c2a1b2c3d4e5f60102";
    private const string PatientUserId = "64b7f9c2a1b2c3d4e5f60301";
    private const string DoctorId = "64b7f9c2a1b2c3d4e5f60201";
    private const string OtherDoctorId = "64b7f9c2a1b2c3d4e5f60202";
    private const string DoctorUserId = "64b7f9c2a1b2c3d4e5f60302";
    private const string RecordId = "64b7f9c2a1b2c3d4e5f60501";

    private static readonly DateOnly TestDate = new(2030, 1, 7);
    private static readonly TimeSpan KolkataOffset = TimeSpan.FromMinutes(330);

    private readonly Mock<IMedicalRecordRepository> _records = new();
    private readonly Mock<IPrescriptionRepository> _prescriptions = new();
    private readonly Mock<IAppointmentRepository> _appointments = new();
    private readonly Mock<IPatientRepository> _patients = new();
    private readonly Mock<IDoctorRepository> _doctors = new();
    private readonly Mock<IUserRepository> _users = new();

    public MedicalRecordServiceTests()
    {
        _records
            .Setup(repository => repository.ListByPatientAsync(
                It.IsAny<string>(),
                It.IsAny<int>(),
                It.IsAny<int>()))
            .ReturnsAsync(new List<MedicalRecord>());
        _records
            .Setup(repository => repository.CountByPatientAsync(It.IsAny<string>()))
            .ReturnsAsync(0);
        _records
            .Setup(repository => repository.InsertAsync(It.IsAny<MedicalRecord>()))
            .Returns(Task.CompletedTask);

        _prescriptions
            .Setup(repository => repository.ListByPatientAsync(
                It.IsAny<string>(),
                It.IsAny<int>(),
                It.IsAny<int>()))
            .ReturnsAsync(new List<Prescription>());
        _prescriptions
            .Setup(repository => repository.CountByPatientAsync(It.IsAny<string>()))
            .ReturnsAsync(0);
        _prescriptions
            .Setup(repository => repository.InsertAsync(It.IsAny<Prescription>()))
            .Returns(Task.CompletedTask);

        _appointments
            .Setup(repository => repository.CountAsync(
                It.IsAny<string?>(),
                It.IsAny<string?>(),
                It.IsAny<DateTime?>(),
                It.IsAny<DateTime?>(),
                It.IsAny<string?>()))
            .ReturnsAsync(0);

        _doctors
            .Setup(repository => repository.FindByIdAsync(DoctorId))
            .ReturnsAsync(Doctor());
        _doctors
            .Setup(repository => repository.FindByUserIdAsync(DoctorUserId))
            .ReturnsAsync(Doctor());
        _patients
            .Setup(repository => repository.FindByIdAsync(PatientId))
            .ReturnsAsync(Patient());
        _patients
            .Setup(repository => repository.FindByUserIdAsync(PatientUserId))
            .ReturnsAsync(Patient());
        _users
            .Setup(repository => repository.FindByIdAsync(It.IsAny<string>()))
            .ReturnsAsync((User?)null);
    }

    private MedicalRecordService CreateService(DateTimeOffset? now = null)
    {
        var timeProvider = new FixedTimeProvider(
            now ?? new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero));
        var slotService = new SlotService(
            _appointments.Object,
            Options.Create(new ClinicSettings()),
            timeProvider);

        return new MedicalRecordService(
            _records.Object,
            _prescriptions.Object,
            _appointments.Object,
            _patients.Object,
            _doctors.Object,
            _users.Object,
            slotService,
            timeProvider);
    }

    private static Doctor Doctor(string id = DoctorId, string userId = DoctorUserId) => new()
    {
        Id = id,
        UserId = userId,
        DepartmentId = "64b7f9c2a1b2c3d4e5f60200",
        Specialization = "Cardiology",
        Qualification = "MD",
        ConsultationFee = 500,
        SlotMinutes = 30
    };

    private static Patient Patient(string id = PatientId, string userId = PatientUserId) => new()
    {
        Id = id,
        UserId = userId,
        FullName = "Priya Nair",
        DateOfBirth = new DateTime(1995, 4, 12, 0, 0, 0, DateTimeKind.Utc),
        Gender = "Female",
        Phone = "9876543210"
    };

    private static Appointment ExistingAppointment(
        string status = AppointmentStatuses.Scheduled,
        string doctorId = DoctorId,
        string patientId = PatientId,
        string id = AppointmentId,
        string start = "09:00",
        string end = "09:30") => new()
    {
        Id = id,
        PatientId = patientId,
        DoctorId = doctorId,
        StartTime = Local(start),
        EndTime = Local(end),
        Status = status,
        Reason = "Checkup"
    };

    private static MedicalRecord ExistingRecord(
        string doctorId = DoctorId,
        string patientId = PatientId,
        string? appointmentId = AppointmentId,
        string id = RecordId) => new()
    {
        Id = id,
        DoctorId = doctorId,
        PatientId = patientId,
        AppointmentId = appointmentId,
        Diagnosis = "Flu",
        Symptoms = "Fever",
        Notes = "Rest",
        VisitDate = Local("09:00")
    };

    private static DateTime Local(string time) => ClinicTimeToUtc(time, KolkataOffset);

    private static DateTime ClinicTimeToUtc(string time, TimeSpan offset)
    {
        var parsed = TimeOnly.ParseExact(time, "HH:mm");
        var local = TestDate.ToDateTime(parsed);

        return DateTime.SpecifyKind(local - offset, DateTimeKind.Utc);
    }

    private static CurrentUser PatientUser(string userId = PatientUserId) => new(userId, Roles.Patient);

    private static CurrentUser DoctorUser(string userId = DoctorUserId) => new(userId, Roles.Doctor);

    private static CurrentUser Staff(string role = Roles.Admin) => new("staff-user-1", role);

    private static CreateMedicalRecordRequest RecordRequest(string appointmentId = AppointmentId) => new()
    {
        AppointmentId = appointmentId,
        Diagnosis = "Flu",
        Symptoms = "Fever",
        Notes = "Rest"
    };

    private static CreatePrescriptionRequest PrescriptionRequest(string recordId = RecordId) => new()
    {
        MedicalRecordId = recordId,
        Items = new List<PrescriptionItemRequest>
        {
            new()
            {
                MedicineName = "Paracetamol",
                Dosage = "500mg",
                Frequency = "Twice daily",
                DurationDays = 3,
                Instructions = "After meals"
            }
        }
    };

    [Fact]
    public async Task CreateRecordAsync_AllowsAssignedDoctorForCompletedAppointment()
    {
        MedicalRecord? inserted = null;
        _appointments
            .Setup(repository => repository.FindByIdAsync(AppointmentId))
            .ReturnsAsync(ExistingAppointment(AppointmentStatuses.Completed));
        _records
            .Setup(repository => repository.InsertAsync(It.IsAny<MedicalRecord>()))
            .Callback<MedicalRecord>(record => inserted = record)
            .Returns(Task.CompletedTask);

        var result = await CreateService().CreateRecordAsync(DoctorUser(), RecordRequest());

        Assert.NotNull(inserted);
        Assert.Equal(PatientId, inserted!.PatientId);
        Assert.Equal(DoctorId, inserted.DoctorId);
        Assert.Equal(AppointmentId, inserted.AppointmentId);
        Assert.Equal("Flu", inserted.Diagnosis);
        Assert.Equal("Fever", inserted.Symptoms);
        Assert.Equal("Rest", inserted.Notes);
        Assert.Equal(Local("09:00"), inserted.VisitDate);
        Assert.Equal(PatientId, result.PatientId);
        Assert.Equal(AppointmentId, result.AppointmentId);
    }

    [Fact]
    public async Task CreateRecordAsync_ThrowsConflict_WhenRecordAlreadyExistsForAppointment()
    {
        _appointments
            .Setup(repository => repository.FindByIdAsync(AppointmentId))
            .ReturnsAsync(ExistingAppointment(AppointmentStatuses.Completed));
        _records
            .Setup(repository => repository.ExistsByAppointmentIdAsync(AppointmentId))
            .ReturnsAsync(true);

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().CreateRecordAsync(DoctorUser(), RecordRequest()));

        Assert.Equal(409, exception.StatusCode);
        Assert.Equal("CONFLICT", exception.Code);
        Assert.Equal("A record already exists for this appointment.", exception.Message);
        _records.Verify(
            repository => repository.InsertAsync(It.IsAny<MedicalRecord>()),
            Times.Never);
    }

    [Fact]
    public async Task CreateRecordAsync_AllowsAssignedDoctorForScheduledAppointmentToday()
    {
        _appointments
            .Setup(repository => repository.FindByIdAsync(AppointmentId))
            .ReturnsAsync(ExistingAppointment(AppointmentStatuses.Scheduled));
        var now = new DateTimeOffset(Local("08:00"));

        var result = await CreateService(now).CreateRecordAsync(DoctorUser(), RecordRequest());

        Assert.Equal(PatientId, result.PatientId);
        Assert.Equal(AppointmentId, result.AppointmentId);
        _records.Verify(
            repository => repository.InsertAsync(It.IsAny<MedicalRecord>()),
            Times.Once);
    }

    [Fact]
    public async Task CreateRecordAsync_ThrowsConflict_WhenScheduledAppointmentIsNotToday()
    {
        _appointments
            .Setup(repository => repository.FindByIdAsync(AppointmentId))
            .ReturnsAsync(ExistingAppointment(AppointmentStatuses.Scheduled));

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().CreateRecordAsync(DoctorUser(), RecordRequest()));

        Assert.Equal(409, exception.StatusCode);
        _records.Verify(
            repository => repository.InsertAsync(It.IsAny<MedicalRecord>()),
            Times.Never);
    }

    [Theory]
    [InlineData(AppointmentStatuses.Cancelled)]
    [InlineData(AppointmentStatuses.NoShow)]
    public async Task CreateRecordAsync_ThrowsConflict_ForCancelledOrNoShowAppointment(string status)
    {
        _appointments
            .Setup(repository => repository.FindByIdAsync(AppointmentId))
            .ReturnsAsync(ExistingAppointment(status));

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().CreateRecordAsync(DoctorUser(), RecordRequest()));

        Assert.Equal(409, exception.StatusCode);
        _records.Verify(
            repository => repository.InsertAsync(It.IsAny<MedicalRecord>()),
            Times.Never);
    }

    [Fact]
    public async Task CreateRecordAsync_ThrowsForbidden_WhenDoctorIsNotAssignedToAppointment()
    {
        _appointments
            .Setup(repository => repository.FindByIdAsync(AppointmentId))
            .ReturnsAsync(ExistingAppointment(
                AppointmentStatuses.Completed,
                doctorId: OtherDoctorId));

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().CreateRecordAsync(DoctorUser(), RecordRequest()));

        Assert.Equal(403, exception.StatusCode);
        _records.Verify(
            repository => repository.InsertAsync(It.IsAny<MedicalRecord>()),
            Times.Never);
    }

    [Theory]
    [InlineData(Roles.Admin)]
    [InlineData(Roles.Receptionist)]
    [InlineData(Roles.Patient)]
    public async Task CreateRecordAsync_ThrowsForbidden_ForNonDoctorRole(string role)
    {
        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().CreateRecordAsync(new CurrentUser("user-1", role), RecordRequest()));

        Assert.Equal(403, exception.StatusCode);
        _appointments.Verify(
            repository => repository.FindByIdAsync(It.IsAny<string>()),
            Times.Never);
        _records.Verify(
            repository => repository.InsertAsync(It.IsAny<MedicalRecord>()),
            Times.Never);
    }

    [Fact]
    public async Task CreateRecordAsync_ThrowsNotFound_WhenAppointmentDoesNotExist()
    {
        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().CreateRecordAsync(DoctorUser(), RecordRequest()));

        Assert.Equal(404, exception.StatusCode);
        _records.Verify(
            repository => repository.InsertAsync(It.IsAny<MedicalRecord>()),
            Times.Never);
    }

    [Fact]
    public async Task CreatePrescriptionAsync_AllowsAssignedDoctorForOwnRecordOnCompletedAppointment()
    {
        Prescription? inserted = null;
        _records
            .Setup(repository => repository.FindByIdAsync(RecordId))
            .ReturnsAsync(ExistingRecord());
        _appointments
            .Setup(repository => repository.FindByIdAsync(AppointmentId))
            .ReturnsAsync(ExistingAppointment(AppointmentStatuses.Completed));
        _prescriptions
            .Setup(repository => repository.InsertAsync(It.IsAny<Prescription>()))
            .Callback<Prescription>(prescription => inserted = prescription)
            .Returns(Task.CompletedTask);

        var result = await CreateService().CreatePrescriptionAsync(
            DoctorUser(),
            PrescriptionRequest());

        Assert.NotNull(inserted);
        Assert.Equal(PatientId, inserted!.PatientId);
        Assert.Equal(DoctorId, inserted.DoctorId);
        Assert.Equal(RecordId, inserted.MedicalRecordId);
        Assert.Single(inserted.Items);
        Assert.Equal("Paracetamol", inserted.Items[0].MedicineName);
        Assert.Equal("500mg", inserted.Items[0].Dosage);
        Assert.Equal(3, inserted.Items[0].DurationDays);
        Assert.Equal(RecordId, result.MedicalRecordId);
        Assert.Single(result.Items);
    }

    [Fact]
    public async Task CreatePrescriptionAsync_AllowsScheduledAppointmentToday()
    {
        _records
            .Setup(repository => repository.FindByIdAsync(RecordId))
            .ReturnsAsync(ExistingRecord());
        _appointments
            .Setup(repository => repository.FindByIdAsync(AppointmentId))
            .ReturnsAsync(ExistingAppointment(AppointmentStatuses.Scheduled));
        var now = new DateTimeOffset(Local("08:00"));

        await CreateService(now).CreatePrescriptionAsync(DoctorUser(), PrescriptionRequest());

        _prescriptions.Verify(
            repository => repository.InsertAsync(It.IsAny<Prescription>()),
            Times.Once);
    }

    [Theory]
    [InlineData(AppointmentStatuses.Scheduled)]
    [InlineData(AppointmentStatuses.Cancelled)]
    [InlineData(AppointmentStatuses.NoShow)]
    public async Task CreatePrescriptionAsync_ThrowsConflict_ForDisallowedAppointmentState(string status)
    {
        _records
            .Setup(repository => repository.FindByIdAsync(RecordId))
            .ReturnsAsync(ExistingRecord());
        _appointments
            .Setup(repository => repository.FindByIdAsync(AppointmentId))
            .ReturnsAsync(ExistingAppointment(status));

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().CreatePrescriptionAsync(DoctorUser(), PrescriptionRequest()));

        Assert.Equal(409, exception.StatusCode);
        _prescriptions.Verify(
            repository => repository.InsertAsync(It.IsAny<Prescription>()),
            Times.Never);
    }

    [Fact]
    public async Task CreatePrescriptionAsync_ThrowsForbidden_WhenRecordBelongsToAnotherDoctor()
    {
        _records
            .Setup(repository => repository.FindByIdAsync(RecordId))
            .ReturnsAsync(ExistingRecord(doctorId: OtherDoctorId));

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().CreatePrescriptionAsync(DoctorUser(), PrescriptionRequest()));

        Assert.Equal(403, exception.StatusCode);
        _prescriptions.Verify(
            repository => repository.InsertAsync(It.IsAny<Prescription>()),
            Times.Never);
    }

    [Fact]
    public async Task CreatePrescriptionAsync_ThrowsForbidden_WhenRecordAppointmentBelongsToAnotherDoctor()
    {
        _records
            .Setup(repository => repository.FindByIdAsync(RecordId))
            .ReturnsAsync(ExistingRecord());
        _appointments
            .Setup(repository => repository.FindByIdAsync(AppointmentId))
            .ReturnsAsync(ExistingAppointment(
                AppointmentStatuses.Completed,
                doctorId: OtherDoctorId));

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().CreatePrescriptionAsync(DoctorUser(), PrescriptionRequest()));

        Assert.Equal(403, exception.StatusCode);
        _prescriptions.Verify(
            repository => repository.InsertAsync(It.IsAny<Prescription>()),
            Times.Never);
    }

    [Fact]
    public async Task CreatePrescriptionAsync_ThrowsNotFound_WhenRecordDoesNotExist()
    {
        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().CreatePrescriptionAsync(DoctorUser(), PrescriptionRequest()));

        Assert.Equal(404, exception.StatusCode);
        _prescriptions.Verify(
            repository => repository.InsertAsync(It.IsAny<Prescription>()),
            Times.Never);
    }

    [Theory]
    [InlineData(Roles.Admin)]
    [InlineData(Roles.Receptionist)]
    [InlineData(Roles.Patient)]
    public async Task CreatePrescriptionAsync_ThrowsForbidden_ForNonDoctorRole(string role)
    {
        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().CreatePrescriptionAsync(
                new CurrentUser("user-1", role),
                PrescriptionRequest()));

        Assert.Equal(403, exception.StatusCode);
        _records.Verify(
            repository => repository.FindByIdAsync(It.IsAny<string>()),
            Times.Never);
        _prescriptions.Verify(
            repository => repository.InsertAsync(It.IsAny<Prescription>()),
            Times.Never);
    }

    [Fact]
    public async Task CreatePrescriptionAsync_ThrowsValidation_WhenItemsAreEmpty()
    {
        var request = new CreatePrescriptionRequest
        {
            MedicalRecordId = RecordId,
            Items = new List<PrescriptionItemRequest>()
        };

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().CreatePrescriptionAsync(DoctorUser(), request));

        Assert.Equal(400, exception.StatusCode);
        _prescriptions.Verify(
            repository => repository.InsertAsync(It.IsAny<Prescription>()),
            Times.Never);
    }

    [Fact]
    public async Task ListRecordsAsync_AllowsPatientToReadOwnRecords()
    {
        _records
            .Setup(repository => repository.ListByPatientAsync(PatientId, 0, 20))
            .ReturnsAsync(new List<MedicalRecord> { ExistingRecord() });
        _records
            .Setup(repository => repository.CountByPatientAsync(PatientId))
            .ReturnsAsync(1);

        var result = await CreateService().ListRecordsAsync(PatientUser(), PatientId, 1, 20);

        Assert.Equal(1, result.Total);
        Assert.Single(result.Items);
        Assert.Equal(RecordId, result.Items[0].Id);
        _records.Verify(
            repository => repository.ListByPatientAsync(PatientId, 0, 20),
            Times.Once);
    }

    [Fact]
    public async Task ListPrescriptionsAsync_AllowsPatientToReadOwnPrescriptions()
    {
        var prescription = new Prescription
        {
            Id = "64b7f9c2a1b2c3d4e5f60601",
            DoctorId = DoctorId,
            PatientId = PatientId,
            MedicalRecordId = RecordId,
            Items = new List<PrescriptionItem>
            {
                new() { MedicineName = "Paracetamol", DurationDays = 3 }
            }
        };
        _prescriptions
            .Setup(repository => repository.ListByPatientAsync(PatientId, 0, 20))
            .ReturnsAsync(new List<Prescription> { prescription });
        _prescriptions
            .Setup(repository => repository.CountByPatientAsync(PatientId))
            .ReturnsAsync(1);

        var result = await CreateService().ListPrescriptionsAsync(PatientUser(), PatientId, 1, 20);

        Assert.Equal(1, result.Total);
        Assert.Single(result.Items);
        Assert.Equal(prescription.Id, result.Items[0].Id);
    }

    [Fact]
    public async Task ListRecordsAsync_ThrowsForbidden_WhenPatientReadsAnotherPatientsRecords()
    {
        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().ListRecordsAsync(PatientUser(), OtherPatientId, 1, 20));

        Assert.Equal(403, exception.StatusCode);
        _records.Verify(
            repository => repository.ListByPatientAsync(
                It.IsAny<string>(),
                It.IsAny<int>(),
                It.IsAny<int>()),
            Times.Never);
    }

    [Fact]
    public async Task ListPrescriptionsAsync_ThrowsForbidden_WhenPatientReadsAnotherPatientsPrescriptions()
    {
        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().ListPrescriptionsAsync(PatientUser(), OtherPatientId, 1, 20));

        Assert.Equal(403, exception.StatusCode);
        _prescriptions.Verify(
            repository => repository.ListByPatientAsync(
                It.IsAny<string>(),
                It.IsAny<int>(),
                It.IsAny<int>()),
            Times.Never);
    }

    [Fact]
    public async Task ListRecordsAsync_ThrowsForbidden_ForReceptionist()
    {
        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().ListRecordsAsync(Staff(Roles.Receptionist), PatientId, 1, 20));

        Assert.Equal(403, exception.StatusCode);
        _records.Verify(
            repository => repository.ListByPatientAsync(
                It.IsAny<string>(),
                It.IsAny<int>(),
                It.IsAny<int>()),
            Times.Never);
    }

    [Fact]
    public async Task ListPrescriptionsAsync_ThrowsForbidden_ForReceptionist()
    {
        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().ListPrescriptionsAsync(Staff(Roles.Receptionist), PatientId, 1, 20));

        Assert.Equal(403, exception.StatusCode);
        _prescriptions.Verify(
            repository => repository.ListByPatientAsync(
                It.IsAny<string>(),
                It.IsAny<int>(),
                It.IsAny<int>()),
            Times.Never);
    }

    [Fact]
    public async Task ListRecordsAsync_AllowsDoctor_WhenPatientHasAppointment()
    {
        _appointments
            .Setup(repository => repository.HasScheduledOrCompletedAppointmentAsync(DoctorId, PatientId))
            .ReturnsAsync(true);

        var result = await CreateService().ListRecordsAsync(DoctorUser(), PatientId, 1, 20);

        Assert.Equal(0, result.Total);
        _appointments.Verify(
            repository => repository.HasScheduledOrCompletedAppointmentAsync(DoctorId, PatientId),
            Times.Once);
    }

    [Fact]
    public async Task ListPrescriptionsAsync_AllowsDoctor_WhenPatientHasAppointment()
    {
        _appointments
            .Setup(repository => repository.HasScheduledOrCompletedAppointmentAsync(DoctorId, PatientId))
            .ReturnsAsync(true);

        var result = await CreateService().ListPrescriptionsAsync(DoctorUser(), PatientId, 1, 20);

        Assert.Equal(0, result.Total);
    }

    [Fact]
    public async Task ListRecordsAsync_ThrowsForbidden_WhenDoctorOnlyHasCancelledAppointment()
    {
        _appointments
            .Setup(repository => repository.HasScheduledOrCompletedAppointmentAsync(DoctorId, PatientId))
            .ReturnsAsync(false);

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().ListRecordsAsync(DoctorUser(), PatientId, 1, 20));

        Assert.Equal(403, exception.StatusCode);
        _records.Verify(
            repository => repository.ListByPatientAsync(
                It.IsAny<string>(),
                It.IsAny<int>(),
                It.IsAny<int>()),
            Times.Never);
    }

    [Fact]
    public async Task ListPrescriptionsAsync_AllowsDoctor_WhenPatientHasScheduledAppointment()
    {
        _appointments
            .Setup(repository => repository.HasScheduledOrCompletedAppointmentAsync(DoctorId, PatientId))
            .ReturnsAsync(true);

        var result = await CreateService().ListPrescriptionsAsync(DoctorUser(), PatientId, 1, 20);

        Assert.Equal(0, result.Total);
        _appointments.Verify(
            repository => repository.HasScheduledOrCompletedAppointmentAsync(DoctorId, PatientId),
            Times.Once);
    }

    [Fact]
    public async Task ListRecordsAsync_AllowsDoctor_WhenPatientHasCompletedAppointment()
    {
        _appointments
            .Setup(repository => repository.HasScheduledOrCompletedAppointmentAsync(DoctorId, PatientId))
            .ReturnsAsync(true);

        var result = await CreateService().ListRecordsAsync(DoctorUser(), PatientId, 1, 20);

        Assert.Equal(0, result.Total);
        _appointments.Verify(
            repository => repository.HasScheduledOrCompletedAppointmentAsync(DoctorId, PatientId),
            Times.Once);
    }

    [Fact]
    public async Task ListRecordsAsync_ThrowsForbidden_WhenDoctorHasNoAppointmentWithPatient()
    {
        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().ListRecordsAsync(DoctorUser(), PatientId, 1, 20));

        Assert.Equal(403, exception.StatusCode);
        _records.Verify(
            repository => repository.ListByPatientAsync(
                It.IsAny<string>(),
                It.IsAny<int>(),
                It.IsAny<int>()),
            Times.Never);
    }

    [Fact]
    public async Task ListPrescriptionsAsync_ThrowsForbidden_WhenDoctorHasNoAppointmentWithPatient()
    {
        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().ListPrescriptionsAsync(DoctorUser(), PatientId, 1, 20));

        Assert.Equal(403, exception.StatusCode);
        _prescriptions.Verify(
            repository => repository.ListByPatientAsync(
                It.IsAny<string>(),
                It.IsAny<int>(),
                It.IsAny<int>()),
            Times.Never);
    }

    [Fact]
    public async Task ListRecordsAsync_AllowsAdminToReadAnyPatientsRecords()
    {
        var result = await CreateService().ListRecordsAsync(Staff(Roles.Admin), PatientId, 1, 20);

        Assert.Equal(0, result.Total);
        _appointments.Verify(
            repository => repository.CountAsync(
                It.IsAny<string?>(),
                It.IsAny<string?>(),
                It.IsAny<DateTime?>(),
                It.IsAny<DateTime?>(),
                It.IsAny<string?>()),
            Times.Never);
    }

    [Fact]
    public async Task ListPrescriptionsAsync_AllowsAdminToReadAnyPatientsPrescriptions()
    {
        var result = await CreateService().ListPrescriptionsAsync(
            Staff(Roles.Admin),
            PatientId,
            1,
            20);

        Assert.Equal(0, result.Total);
        _appointments.Verify(
            repository => repository.CountAsync(
                It.IsAny<string?>(),
                It.IsAny<string?>(),
                It.IsAny<DateTime?>(),
                It.IsAny<DateTime?>(),
                It.IsAny<string?>()),
            Times.Never);
    }

    private sealed class FixedTimeProvider : TimeProvider
    {
        private readonly DateTimeOffset _now;

        public FixedTimeProvider(DateTimeOffset now)
        {
            _now = now;
        }

        public override DateTimeOffset GetUtcNow() => _now;
    }
}
