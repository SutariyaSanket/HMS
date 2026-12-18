using Hms.Api.Config;
using Hms.Api.Dtos;
using Hms.Api.Middleware;
using Hms.Api.Models;
using Hms.Api.Services;
using Microsoft.Extensions.Options;
using Moq;

namespace Hms.Api.Tests.Services;

public class AppointmentServiceTests
{
    private const string AppointmentId = "64b7f9c2a1b2c3d4e5f60401";
    private const string PatientId = "64b7f9c2a1b2c3d4e5f60101";
    private const string OtherPatientId = "64b7f9c2a1b2c3d4e5f60102";
    private const string PatientUserId = "64b7f9c2a1b2c3d4e5f60301";
    private const string DoctorId = "64b7f9c2a1b2c3d4e5f60201";
    private const string OtherDoctorId = "64b7f9c2a1b2c3d4e5f60202";
    private const string DoctorUserId = "64b7f9c2a1b2c3d4e5f60302";

    private static readonly DateOnly TestDate = new(2030, 1, 7);
    private static readonly TimeSpan KolkataOffset = TimeSpan.FromMinutes(330);

    private readonly Mock<IAppointmentRepository> _appointments = new();
    private readonly Mock<IDoctorRepository> _doctors = new();
    private readonly Mock<IPatientRepository> _patients = new();
    private readonly Mock<IUserRepository> _users = new();

    public AppointmentServiceTests()
    {
        _appointments
            .Setup(repository => repository.GetByDoctorAndRangeAsync(
                It.IsAny<string>(),
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>()))
            .ReturnsAsync(new List<Appointment>());
        _appointments
            .Setup(repository => repository.ListAsync(
                It.IsAny<string?>(),
                It.IsAny<string?>(),
                It.IsAny<DateTime?>(),
                It.IsAny<DateTime?>(),
                It.IsAny<string?>(),
                It.IsAny<int>(),
                It.IsAny<int>()))
            .ReturnsAsync(new List<Appointment>());
        _appointments
            .Setup(repository => repository.CountAsync(
                It.IsAny<string?>(),
                It.IsAny<string?>(),
                It.IsAny<DateTime?>(),
                It.IsAny<DateTime?>(),
                It.IsAny<string?>()))
            .ReturnsAsync(0);
        _appointments
            .Setup(repository => repository.InsertAsync(It.IsAny<Appointment>()))
            .Returns(Task.CompletedTask);
        _appointments
            .Setup(repository => repository.UpdateAsync(It.IsAny<Appointment>()))
            .Returns(Task.CompletedTask);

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

    private AppointmentService CreateService(DateTimeOffset? now = null)
    {
        var timeProvider = new FixedTimeProvider(
            now ?? new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero));
        var slotService = new SlotService(
            _appointments.Object,
            Options.Create(new ClinicSettings()),
            timeProvider);

        return new AppointmentService(
            _appointments.Object,
            _doctors.Object,
            _patients.Object,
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
        SlotMinutes = 30,
        Availability = new List<AvailabilitySlot>
        {
            new()
            {
                DayOfWeek = (int)TestDate.DayOfWeek,
                StartTime = "09:00",
                EndTime = "11:00"
            }
        }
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
        string start,
        string end,
        string status = AppointmentStatuses.Scheduled,
        string patientId = PatientId,
        string doctorId = DoctorId,
        string? id = null) => new()
    {
        Id = id ?? "64b7f9c2a1b2c3d4e5f60499",
        PatientId = patientId,
        DoctorId = doctorId,
        StartTime = Local(start),
        EndTime = Local(end),
        Status = status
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

    private static CreateAppointmentRequest BookingRequest(
        DateTime? start = null,
        string? patientId = null) => new()
    {
        PatientId = patientId,
        DoctorId = DoctorId,
        StartTime = start ?? Local("09:00"),
        Reason = "Checkup"
    };

    [Fact]
    public async Task CreateAsync_BooksSlotWithinAvailability()
    {
        Appointment? inserted = null;
        _appointments
            .Setup(repository => repository.InsertAsync(It.IsAny<Appointment>()))
            .Callback<Appointment>(appointment => inserted = appointment)
            .Returns(Task.CompletedTask);

        var result = await CreateService().CreateAsync(PatientUser(), BookingRequest());

        Assert.NotNull(inserted);
        Assert.Equal(PatientId, inserted!.PatientId);
        Assert.Equal(DoctorId, inserted.DoctorId);
        Assert.Equal(Local("09:00"), inserted.StartTime);
        Assert.Equal(Local("09:30"), inserted.EndTime);
        Assert.Equal(AppointmentStatuses.Scheduled, inserted.Status);
        Assert.Equal(Local("09:00"), result.StartTime);
        Assert.Equal(Local("09:30"), result.EndTime);
    }

    [Fact]
    public async Task CreateAsync_ThrowsConflict_WhenTimeIsOutsideAvailability()
    {
        var request = BookingRequest(Local("11:00"));

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().CreateAsync(PatientUser(), request));

        Assert.Equal(409, exception.StatusCode);
        Assert.Equal("CONFLICT", exception.Code);
        _appointments.Verify(
            repository => repository.InsertAsync(It.IsAny<Appointment>()),
            Times.Never);
    }

    [Fact]
    public async Task CreateAsync_ThrowsConflict_WhenBookingIsInPast()
    {
        var now = new DateTimeOffset(Local("10:00"));

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService(now).CreateAsync(PatientUser(), BookingRequest(Local("09:00"))));

        Assert.Equal(409, exception.StatusCode);
        _appointments.Verify(
            repository => repository.InsertAsync(It.IsAny<Appointment>()),
            Times.Never);
    }

    [Fact]
    public async Task CreateAsync_ThrowsConflict_WhenAppointmentOverlaps()
    {
        _appointments
            .Setup(repository => repository.GetByDoctorAndRangeAsync(
                DoctorId,
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>()))
            .ReturnsAsync(new List<Appointment>
            {
                ExistingAppointment("08:45", "09:15")
            });

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().CreateAsync(PatientUser(), BookingRequest(Local("09:00"))));

        Assert.Equal(409, exception.StatusCode);
        Assert.Equal("CONFLICT", exception.Code);
        _appointments.Verify(
            repository => repository.InsertAsync(It.IsAny<Appointment>()),
            Times.Never);
    }

    [Fact]
    public async Task CreateAsync_IgnoresCancelledAppointments_WhenCheckingOverlap()
    {
        _appointments
            .Setup(repository => repository.GetByDoctorAndRangeAsync(
                DoctorId,
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>()))
            .ReturnsAsync(new List<Appointment>
            {
                ExistingAppointment("09:00", "09:30", AppointmentStatuses.Cancelled)
            });

        var result = await CreateService().CreateAsync(PatientUser(), BookingRequest(Local("09:00")));

        Assert.Equal(AppointmentStatuses.Scheduled, result.Status);
        _appointments.Verify(
            repository => repository.InsertAsync(It.IsAny<Appointment>()),
            Times.Once);
    }

    [Fact]
    public async Task CreateAsync_ThrowsForbidden_ForDoctorRole()
    {
        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().CreateAsync(DoctorUser(), BookingRequest()));

        Assert.Equal(403, exception.StatusCode);
        _appointments.Verify(
            repository => repository.InsertAsync(It.IsAny<Appointment>()),
            Times.Never);
    }

    [Fact]
    public async Task RescheduleAsync_ThrowsConflict_WhenExistingAppointmentIsInPast()
    {
        var appointment = ExistingAppointment(
            "09:00",
            "09:30",
            id: AppointmentId);
        appointment.StartTime = new DateTime(2029, 12, 31, 10, 0, 0, DateTimeKind.Utc);
        appointment.EndTime = appointment.StartTime.AddMinutes(30);
        _appointments
            .Setup(repository => repository.FindByIdAsync(AppointmentId))
            .ReturnsAsync(appointment);

        var request = new RescheduleAppointmentRequest { StartTime = Local("10:00") };
        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().RescheduleAsync(Staff(), AppointmentId, request));

        Assert.Equal(409, exception.StatusCode);
        _appointments.Verify(
            repository => repository.UpdateAsync(It.IsAny<Appointment>()),
            Times.Never);
    }

    [Fact]
    public async Task RescheduleAsync_ThrowsConflict_WhenNewTimeIsInPast()
    {
        var appointment = ExistingAppointment(
            "09:30",
            "10:00",
            id: AppointmentId);
        _appointments
            .Setup(repository => repository.FindByIdAsync(AppointmentId))
            .ReturnsAsync(appointment);

        var now = new DateTimeOffset(Local("09:15"));
        var request = new RescheduleAppointmentRequest { StartTime = Local("09:00") };
        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService(now).RescheduleAsync(Staff(), AppointmentId, request));

        Assert.Equal(409, exception.StatusCode);
        _appointments.Verify(
            repository => repository.UpdateAsync(It.IsAny<Appointment>()),
            Times.Never);
    }

    [Fact]
    public async Task RescheduleAsync_ThrowsConflict_WhenNewSlotOutsideAvailability()
    {
        var appointment = ExistingAppointment(
            "09:00",
            "09:30",
            id: AppointmentId);
        _appointments
            .Setup(repository => repository.FindByIdAsync(AppointmentId))
            .ReturnsAsync(appointment);

        var request = new RescheduleAppointmentRequest { StartTime = Local("11:00") };
        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().RescheduleAsync(Staff(), AppointmentId, request));

        Assert.Equal(409, exception.StatusCode);
        _appointments.Verify(
            repository => repository.UpdateAsync(It.IsAny<Appointment>()),
            Times.Never);
    }

    [Fact]
    public async Task RescheduleAsync_ThrowsConflict_WhenNewSlotOverlapsAnotherAppointment()
    {
        var appointment = ExistingAppointment(
            "09:00",
            "09:30",
            id: AppointmentId);
        _appointments
            .Setup(repository => repository.FindByIdAsync(AppointmentId))
            .ReturnsAsync(appointment);
        _appointments
            .Setup(repository => repository.GetByDoctorAndRangeAsync(
                DoctorId,
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>()))
            .ReturnsAsync(new List<Appointment>
            {
                appointment,
                ExistingAppointment("09:30", "10:00")
            });

        var request = new RescheduleAppointmentRequest { StartTime = Local("09:30") };
        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().RescheduleAsync(Staff(), AppointmentId, request));

        Assert.Equal(409, exception.StatusCode);
        _appointments.Verify(
            repository => repository.UpdateAsync(It.IsAny<Appointment>()),
            Times.Never);
    }

    [Theory]
    [InlineData(AppointmentStatuses.Completed)]
    [InlineData(AppointmentStatuses.Cancelled)]
    [InlineData(AppointmentStatuses.NoShow)]
    public async Task UpdateStatusAsync_AllowsScheduledToTerminalStatus(string nextStatus)
    {
        var appointment = ExistingAppointment("09:00", "09:30", id: AppointmentId);
        _appointments
            .Setup(repository => repository.FindByIdAsync(AppointmentId))
            .ReturnsAsync(appointment);

        var request = new UpdateAppointmentStatusRequest
        {
            Status = nextStatus,
            CancelledReason = nextStatus == AppointmentStatuses.Cancelled ? "No longer needed" : null
        };

        var result = await CreateService().UpdateStatusAsync(Staff(), AppointmentId, request);

        Assert.Equal(nextStatus, result.Status);
        if (nextStatus == AppointmentStatuses.Cancelled)
        {
            Assert.Equal("No longer needed", result.CancelledReason);
        }
    }

    [Theory]
    [InlineData(AppointmentStatuses.Scheduled, AppointmentStatuses.Scheduled)]
    [InlineData(AppointmentStatuses.Completed, AppointmentStatuses.Cancelled)]
    [InlineData(AppointmentStatuses.Cancelled, AppointmentStatuses.Completed)]
    [InlineData(AppointmentStatuses.NoShow, AppointmentStatuses.Scheduled)]
    [InlineData(AppointmentStatuses.Scheduled, "Unknown")]
    public async Task UpdateStatusAsync_ThrowsConflict_ForInvalidTransition(
        string currentStatus,
        string nextStatus)
    {
        var appointment = ExistingAppointment(
            "09:00",
            "09:30",
            currentStatus,
            id: AppointmentId);
        _appointments
            .Setup(repository => repository.FindByIdAsync(AppointmentId))
            .ReturnsAsync(appointment);

        var request = new UpdateAppointmentStatusRequest { Status = nextStatus };
        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().UpdateStatusAsync(Staff(), AppointmentId, request));

        Assert.Equal(409, exception.StatusCode);
        Assert.Equal("CONFLICT", exception.Code);
        _appointments.Verify(
            repository => repository.UpdateAsync(It.IsAny<Appointment>()),
            Times.Never);
    }

    [Fact]
    public async Task ListAsync_ScopesPatientToListOwnAppointments()
    {
        await CreateService().ListAsync(PatientUser(), null, null, null, null, 1, 20);

        _appointments.Verify(
            repository => repository.CountAsync(
                null,
                PatientId,
                null,
                null,
                null),
            Times.Once);
        _appointments.Verify(
            repository => repository.ListAsync(
                null,
                PatientId,
                null,
                null,
                null,
                0,
                20),
            Times.Once);
    }

    [Fact]
    public async Task ListAsync_ScopesDoctorToListOwnAppointments()
    {
        await CreateService().ListAsync(DoctorUser(), null, null, null, null, 1, 20);

        _appointments.Verify(
            repository => repository.CountAsync(
                DoctorId,
                null,
                null,
                null,
                null),
            Times.Once);
        _appointments.Verify(
            repository => repository.ListAsync(
                DoctorId,
                null,
                null,
                null,
                null,
                0,
                20),
            Times.Once);
    }

    [Fact]
    public async Task ListAsync_PatientCannotFilterAnotherPatientsAppointments()
    {
        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().ListAsync(
                PatientUser(),
                null,
                OtherPatientId,
                null,
                null,
                1,
                20));

        Assert.Equal(403, exception.StatusCode);
    }

    [Fact]
    public async Task ListAsync_DoctorCannotFilterAnotherDoctorsAppointments()
    {
        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().ListAsync(
                DoctorUser(),
                OtherDoctorId,
                null,
                null,
                null,
                1,
                20));

        Assert.Equal(403, exception.StatusCode);
    }

    [Fact]
    public async Task GetByIdAsync_ThrowsForbidden_WhenPatientRequestsAnotherPatientsAppointment()
    {
        _appointments
            .Setup(repository => repository.FindByIdAsync(AppointmentId))
            .ReturnsAsync(ExistingAppointment(
                "09:00",
                "09:30",
                patientId: OtherPatientId,
                id: AppointmentId));

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().GetByIdAsync(PatientUser(), AppointmentId));

        Assert.Equal(403, exception.StatusCode);
    }

    [Fact]
    public async Task GetByIdAsync_ThrowsForbidden_WhenDoctorRequestsAnotherDoctorsAppointment()
    {
        _appointments
            .Setup(repository => repository.FindByIdAsync(AppointmentId))
            .ReturnsAsync(ExistingAppointment(
                "09:00",
                "09:30",
                doctorId: OtherDoctorId,
                id: AppointmentId));

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().GetByIdAsync(DoctorUser(), AppointmentId));

        Assert.Equal(403, exception.StatusCode);
    }

    [Fact]
    public async Task GetByIdAsync_AllowsStaffToReadAnyAppointment()
    {
        _appointments
            .Setup(repository => repository.FindByIdAsync(AppointmentId))
            .ReturnsAsync(ExistingAppointment(
                "09:00",
                "09:30",
                patientId: OtherPatientId,
                doctorId: OtherDoctorId,
                id: AppointmentId));

        var result = await CreateService().GetByIdAsync(Staff(Roles.Receptionist), AppointmentId);

        Assert.Equal(AppointmentId, result.Id);
    }

    [Fact]
    public async Task GetScheduleAsync_ScopesDoctorToOwnNonCancelledAppointmentsFromToday()
    {
        _appointments
            .Setup(repository => repository.ListAsync(
                DoctorId,
                null,
                It.IsAny<DateTime?>(),
                null,
                null,
                0,
                200))
            .ReturnsAsync(new List<Appointment>
            {
                ExistingAppointment("09:00", "09:30", id: AppointmentId),
                ExistingAppointment(
                    "09:30",
                    "10:00",
                    AppointmentStatuses.Cancelled,
                    id: "64b7f9c2a1b2c3d4e5f60402")
            });

        var result = await CreateService().GetScheduleAsync(DoctorUser());

        Assert.Single(result);
        Assert.Equal(AppointmentId, result[0].Id);
        _appointments.Verify(
            repository => repository.ListAsync(
                DoctorId,
                null,
                new DateTime(2029, 12, 31, 18, 30, 0, DateTimeKind.Utc),
                null,
                null,
                0,
                200),
            Times.Once);
    }

    [Theory]
    [InlineData(Roles.Patient)]
    [InlineData(Roles.Receptionist)]
    [InlineData(Roles.Admin)]
    public async Task GetScheduleAsync_ThrowsForbidden_ForNonDoctorRole(string role)
    {
        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().GetScheduleAsync(new CurrentUser("user-1", role)));

        Assert.Equal(403, exception.StatusCode);
        _appointments.Verify(
            repository => repository.ListAsync(
                It.IsAny<string?>(),
                It.IsAny<string?>(),
                It.IsAny<DateTime?>(),
                It.IsAny<DateTime?>(),
                It.IsAny<string?>(),
                It.IsAny<int>(),
                It.IsAny<int>()),
            Times.Never);
    }

    [Fact]
    public async Task UpdateStatusAsync_DoctorCanCompleteOwnAppointment()
    {
        var appointment = ExistingAppointment("09:00", "09:30", id: AppointmentId);
        _appointments
            .Setup(repository => repository.FindByIdAsync(AppointmentId))
            .ReturnsAsync(appointment);

        var result = await CreateService().UpdateStatusAsync(
            DoctorUser(),
            AppointmentId,
            new UpdateAppointmentStatusRequest { Status = AppointmentStatuses.Completed });

        Assert.Equal(AppointmentStatuses.Completed, result.Status);
    }

    [Fact]
    public async Task UpdateStatusAsync_ThrowsForbidden_WhenDoctorUpdatesAnotherDoctorsAppointment()
    {
        var appointment = ExistingAppointment(
            "09:00",
            "09:30",
            doctorId: OtherDoctorId,
            id: AppointmentId);
        _appointments
            .Setup(repository => repository.FindByIdAsync(AppointmentId))
            .ReturnsAsync(appointment);

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().UpdateStatusAsync(
                DoctorUser(),
                AppointmentId,
                new UpdateAppointmentStatusRequest { Status = AppointmentStatuses.Completed }));

        Assert.Equal(403, exception.StatusCode);
        _appointments.Verify(
            repository => repository.UpdateAsync(It.IsAny<Appointment>()),
            Times.Never);
    }

    [Fact]
    public async Task CancelAsync_SetsCancelledStatusAndReason()
    {
        var appointment = ExistingAppointment("09:00", "09:30", id: AppointmentId);
        _appointments
            .Setup(repository => repository.FindByIdAsync(AppointmentId))
            .ReturnsAsync(appointment);

        await CreateService().CancelAsync(PatientUser(), AppointmentId, "Feeling better");

        Assert.Equal(AppointmentStatuses.Cancelled, appointment.Status);
        Assert.Equal("Feeling better", appointment.CancelledReason);
        _appointments.Verify(
            repository => repository.UpdateAsync(appointment),
            Times.Once);
    }

    [Fact]
    public async Task CancelAsync_ThrowsConflict_WhenAlreadyCompleted()
    {
        var appointment = ExistingAppointment(
            "09:00",
            "09:30",
            AppointmentStatuses.Completed,
            id: AppointmentId);
        _appointments
            .Setup(repository => repository.FindByIdAsync(AppointmentId))
            .ReturnsAsync(appointment);

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().CancelAsync(Staff(), AppointmentId, null));

        Assert.Equal(409, exception.StatusCode);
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
