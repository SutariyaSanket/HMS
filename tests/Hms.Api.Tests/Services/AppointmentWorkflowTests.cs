using System.Net;
using System.Reflection;
using Hms.Api.Config;
using Hms.Api.Controllers;
using Hms.Api.Dtos;
using Hms.Api.Middleware;
using Hms.Api.Models;
using Hms.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.Core.Clusters;
using MongoDB.Driver.Core.Connections;
using MongoDB.Driver.Core.Servers;
using Moq;

namespace Hms.Api.Tests.Services;

public class AppointmentWorkflowTests
{
    private const string AppointmentId = "64b7f9c2a1b2c3d4e5f60401";
    private const string PatientId = "64b7f9c2a1b2c3d4e5f60101";
    private const string PatientUserId = "64b7f9c2a1b2c3d4e5f60301";
    private const string DoctorId = "64b7f9c2a1b2c3d4e5f60201";
    private const string DoctorUserId = "64b7f9c2a1b2c3d4e5f60302";

    private static readonly DateOnly TestDate = new(2030, 1, 7);
    private static readonly TimeSpan KolkataOffset = TimeSpan.FromMinutes(330);

    private readonly Mock<IAppointmentRepository> _appointments = new();
    private readonly Mock<IDoctorRepository> _doctors = new();
    private readonly Mock<IPatientRepository> _patients = new();
    private readonly Mock<IUserRepository> _users = new();
    private readonly Mock<IHolidayRepository> _holidays = new();
    private readonly Mock<IDoctorScheduleRepository> _schedules = new();

    public AppointmentWorkflowTests()
    {
        _appointments
            .Setup(repository => repository.GetByDoctorAndRangeAsync(
                It.IsAny<string>(),
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>()))
            .ReturnsAsync(new List<Appointment>());
        _appointments
            .Setup(repository => repository.GetByPatientAndRangeAsync(
                It.IsAny<string>(),
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>()))
            .ReturnsAsync(new List<Appointment>());
        _appointments
            .Setup(repository => repository.GetMaxTokenForDoctorDayAsync(
                It.IsAny<string>(),
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>()))
            .ReturnsAsync(0);
        _appointments
            .Setup(repository => repository.ListActiveForDoctorDayAsync(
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

        _holidays
            .Setup(repository => repository.IsHolidayAsync(
                It.IsAny<DateOnly>(),
                It.IsAny<string?>()))
            .ReturnsAsync(false);
        _schedules
            .Setup(repository => repository.IsOnLeaveAsync(
                It.IsAny<string>(),
                It.IsAny<DateOnly>()))
            .ReturnsAsync(false);
        _schedules
            .Setup(repository => repository.FindAsync(
                It.IsAny<string>(),
                It.IsAny<int>()))
            .ReturnsAsync((DoctorSchedule?)null);
    }

    private AppointmentService CreateService(DateTimeOffset? now = null)
    {
        var timeProvider = new FixedTimeProvider(
            now ?? new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero));
        var slotService = new SlotService(
            _appointments.Object,
            Options.Create(new ClinicSettings()),
            timeProvider,
            _holidays.Object,
            _schedules.Object);

        return new AppointmentService(
            _appointments.Object,
            _doctors.Object,
            _patients.Object,
            _users.Object,
            slotService,
            timeProvider,
            _holidays.Object,
            _schedules.Object);
    }

    private static Doctor Doctor(string departmentCode = "CAR") => new()
    {
        Id = DoctorId,
        UserId = DoctorUserId,
        DepartmentId = "64b7f9c2a1b2c3d4e5f60200",
        DepartmentCode = departmentCode,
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

    private static Patient Patient() => new()
    {
        Id = PatientId,
        UserId = PatientUserId,
        UHID = "SNJ-0001",
        FullName = "Priya Nair",
        DateOfBirth = new DateTime(1995, 4, 12, 0, 0, 0, DateTimeKind.Utc),
        Gender = "Female",
        Phone = "9876543210"
    };

    private static DateTime Local(string time)
    {
        var parsed = TimeOnly.ParseExact(time, "HH:mm");
        var local = TestDate.ToDateTime(parsed);

        return DateTime.SpecifyKind(local - KolkataOffset, DateTimeKind.Utc);
    }

    private static CurrentUser PatientUser() => new(PatientUserId, Roles.Patient);

    private static CurrentUser DoctorUser() => new(DoctorUserId, Roles.Doctor);

    private static CurrentUser Staff(string role = Roles.Admin) => new("staff-user-1", role);

    private static CreateAppointmentRequest BookingRequest(string? type = null) => new()
    {
        PatientId = PatientId,
        DoctorId = DoctorId,
        StartTime = Local("09:00"),
        Reason = "Checkup",
        Type = type
    };

    [Fact]
    public async Task CreateAsync_ThrowsConflict_WhenDateIsHoliday()
    {
        _holidays
            .Setup(repository => repository.IsHolidayAsync(TestDate, "CAR"))
            .ReturnsAsync(true);

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().CreateAsync(Staff(), BookingRequest()));

        Assert.Equal(409, exception.StatusCode);
        Assert.Contains("holiday", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task CreateAsync_ThrowsConflict_WhenDoctorIsOnLeave()
    {
        _schedules
            .Setup(repository => repository.IsOnLeaveAsync(DoctorId, TestDate))
            .ReturnsAsync(true);

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().CreateAsync(Staff(), BookingRequest()));

        Assert.Equal(409, exception.StatusCode);
        Assert.Contains("leave", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task CreateAsync_ThrowsConflict_WhenDoctorIsOffOnThatDay()
    {
        _schedules
            .Setup(repository => repository.FindAsync(DoctorId, (int)TestDate.DayOfWeek))
            .ReturnsAsync(new DoctorSchedule
            {
                DoctorId = DoctorId,
                DayOfWeek = (int)TestDate.DayOfWeek,
                IsOff = true
            });

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().CreateAsync(Staff(), BookingRequest()));

        Assert.Equal(409, exception.StatusCode);
    }

    [Fact]
    public async Task CreateAsync_ThrowsConflict_WhenSessionCapacityReached()
    {
        _schedules
            .Setup(repository => repository.FindAsync(DoctorId, (int)TestDate.DayOfWeek))
            .ReturnsAsync(new DoctorSchedule
            {
                DoctorId = DoctorId,
                DayOfWeek = (int)TestDate.DayOfWeek,
                Sessions = new List<ScheduleSession>
                {
                    new()
                    {
                        Start = "09:00",
                        End = "11:00",
                        SlotMinutes = 30,
                        MaxPatients = 1
                    }
                }
            });
        _appointments
            .Setup(repository => repository.ListActiveForDoctorDayAsync(
                DoctorId,
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>()))
            .ReturnsAsync(new List<Appointment>
            {
                new()
                {
                    DoctorId = DoctorId,
                    PatientId = "64b7f9c2a1b2c3d4e5f60109",
                    StartTime = Local("09:30"),
                    EndTime = Local("10:00"),
                    Status = AppointmentStatuses.Scheduled
                }
            });

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().CreateAsync(Staff(), BookingRequest()));

        Assert.Equal(409, exception.StatusCode);
        Assert.Equal("This session is fully booked.", exception.Message);
    }

    [Fact]
    public async Task CreateAsync_AssignsNextDailyTokenAndFollowUpFee()
    {
        _appointments
            .Setup(repository => repository.GetMaxTokenForDoctorDayAsync(
                DoctorId,
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>()))
            .ReturnsAsync(4);
        Appointment? inserted = null;
        _appointments
            .Setup(repository => repository.InsertAsync(It.IsAny<Appointment>()))
            .Callback<Appointment>(appointment => inserted = appointment)
            .Returns(Task.CompletedTask);

        var result = await CreateService().CreateAsync(
            PatientUser(),
            BookingRequest(AppointmentTypes.FollowUp));

        Assert.NotNull(inserted);
        Assert.Equal(5, result.TokenNumber);
        Assert.Equal(250, result.Fee);
        Assert.Equal(AppointmentStatuses.Scheduled, result.Status);
        Assert.Equal(PaymentStatuses.Pending, result.PaymentStatus);
    }

    [Fact]
    public async Task CreateAsync_ThrowsConflict_WhenUniqueIndexRejectsDuplicateSlot()
    {
        _appointments
            .Setup(repository => repository.InsertAsync(It.IsAny<Appointment>()))
            .ThrowsAsync(CreateDuplicateKeyWriteException());

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().CreateAsync(PatientUser(), BookingRequest()));

        Assert.Equal(409, exception.StatusCode);
    }

    [Fact]
    public async Task CheckInAsync_RejectsLateArrival_AsNoShow()
    {
        var appointment = new Appointment
        {
            Id = AppointmentId,
            PatientId = PatientId,
            DoctorId = DoctorId,
            StartTime = Local("09:00"),
            EndTime = Local("09:30"),
            Status = AppointmentStatuses.Scheduled
        };
        _appointments
            .Setup(repository => repository.FindByIdAsync(AppointmentId))
            .ReturnsAsync(appointment);
        _appointments
            .Setup(repository => repository.UpdateAsync(It.IsAny<Appointment>()))
            .Returns(Task.CompletedTask);

        // 09:16 IST is past the 15-minute grace window.
        var now = new DateTimeOffset(2030, 1, 7, 3, 46, 0, TimeSpan.Zero);
        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService(now).CheckInAsync(Staff(Roles.Receptionist), AppointmentId));

        Assert.Equal(409, exception.StatusCode);
        Assert.Equal(AppointmentStatuses.NoShow, appointment.Status);
    }

    [Fact]
    public async Task CallNextAsync_StartsConsultationForLowestTokenCheckedIn()
    {
        var later = new Appointment
        {
            Id = "64b7f9c2a1b2c3d4e5f60402",
            PatientId = PatientId,
            DoctorId = DoctorId,
            StartTime = Local("09:30"),
            EndTime = Local("10:00"),
            Status = AppointmentStatuses.CheckedIn,
            TokenNumber = 2
        };
        var earlier = new Appointment
        {
            Id = AppointmentId,
            PatientId = PatientId,
            DoctorId = DoctorId,
            StartTime = Local("09:00"),
            EndTime = Local("09:30"),
            Status = AppointmentStatuses.CheckedIn,
            TokenNumber = 1
        };
        _appointments
            .Setup(repository => repository.ListAsync(
                DoctorId,
                null,
                It.IsAny<DateTime?>(),
                It.IsAny<DateTime?>(),
                AppointmentStatuses.CheckedIn,
                0,
                500))
            .ReturnsAsync(new List<Appointment> { later, earlier });

        var result = await CreateService().CallNextAsync(DoctorUser());

        Assert.Equal(AppointmentId, result.Id);
        Assert.Equal(AppointmentStatuses.InConsultation, result.Status);
        Assert.Equal(1, result.TokenNumber);
    }

    [Fact]
    public async Task RecordPaymentAsync_RequiresReceptionOrAdminRole()
    {
        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().RecordPaymentAsync(
                DoctorUser(),
                AppointmentId,
                new AppointmentPaymentRequest { PaymentMode = PaymentModes.Cash }));

        Assert.Equal(403, exception.StatusCode);
    }

    [Fact]
    public async Task CancelAsync_ThrowsConflict_WithinTwoHoursOfSlot()
    {
        var appointment = new Appointment
        {
            Id = AppointmentId,
            PatientId = PatientId,
            DoctorId = DoctorId,
            StartTime = Local("09:00"),
            EndTime = Local("09:30"),
            Status = AppointmentStatuses.Scheduled
        };
        _appointments
            .Setup(repository => repository.FindByIdAsync(AppointmentId))
            .ReturnsAsync(appointment);

        // 07:30 IST is inside the 2-hour cancellation cutoff.
        var now = new DateTimeOffset(2030, 1, 7, 2, 0, 0, TimeSpan.Zero);
        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService(now).CancelAsync(Staff(Roles.Receptionist), AppointmentId, "Not needed"));

        Assert.Equal(409, exception.StatusCode);
        Assert.Equal(AppointmentStatuses.Scheduled, appointment.Status);
    }

    [Fact]
    public async Task GetQueueAsync_MarksOverdueScheduledAppointmentsAsNoShow()
    {
        var overdue = new Appointment
        {
            Id = "64b7f9c2a1b2c3d4e5f60403",
            PatientId = PatientId,
            DoctorId = DoctorId,
            StartTime = Local("09:00"),
            EndTime = Local("09:30"),
            Status = AppointmentStatuses.Scheduled,
            TokenNumber = 1
        };
        _appointments
            .Setup(repository => repository.ListAsync(
                DoctorId,
                null,
                It.IsAny<DateTime?>(),
                It.IsAny<DateTime?>(),
                null,
                0,
                500))
            .ReturnsAsync(new List<Appointment> { overdue });

        var now = new DateTimeOffset(2030, 1, 7, 4, 0, 0, TimeSpan.Zero); // 09:30 IST
        var items = await CreateService(now).GetQueueAsync(DoctorUser());

        Assert.Equal(AppointmentStatuses.NoShow, overdue.Status);
        Assert.Contains(items, item => item.Id == overdue.Id && item.Status == AppointmentStatuses.NoShow);
    }

    [Fact]
    public void AuthenticatedEndpoints_DeclareExplicitRoleRestrictions()
    {
        AssertEndpointRole<UsersController>(
            nameof(UsersController.ListAsync),
            Roles.Admin);
        AssertEndpointRole<DoctorsController>(
            nameof(DoctorsController.CreateAsync),
            Roles.Admin);
        AssertEndpointRole<AppointmentsController>(
            nameof(AppointmentsController.CreateWalkInAsync),
            Roles.Admin + "," + Roles.Receptionist);
        AssertEndpointRole<HolidaysController>(
            nameof(HolidaysController.CreateAsync),
            Roles.Admin);
        AssertEndpointRole<DashboardController>(
            nameof(DashboardController.GetSummaryAsync),
            Roles.Admin + "," + Roles.Doctor);
    }

    private static void AssertEndpointRole<TController>(string methodName, string expectedRoles)
    {
        var method = typeof(TController).GetMethod(methodName);
        Assert.NotNull(method);

        var authorize = method!.GetCustomAttribute<AuthorizeAttribute>()
            ?? typeof(TController).GetCustomAttribute<AuthorizeAttribute>();
        Assert.NotNull(authorize);
        var actualRoles = authorize?.Roles ?? string.Empty;
        Assert.Equal(
            expectedRoles.Split(',').OrderBy(role => role),
            actualRoles.Split(',').OrderBy(role => role));
    }

    private static MongoWriteException CreateDuplicateKeyWriteException()
    {
        var connectionId = new ConnectionId(
            new ServerId(new ClusterId(), new DnsEndPoint("localhost", 27017)));
        var writeErrorCtor = typeof(WriteError).GetConstructors(
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Single();
        var writeError = writeErrorCtor.Invoke(new object[]
        {
            ServerErrorCategory.DuplicateKey,
            11000,
            "E11000 duplicate key error",
            new BsonDocument()
        });
        var exceptionCtor = typeof(MongoWriteException).GetConstructors(
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .Single(ctor => ctor.GetParameters().Length == 4);

        return (MongoWriteException)exceptionCtor.Invoke(new object?[]
        {
            connectionId,
            writeError,
            null,
            null
        });
    }

    private sealed class FixedTimeProvider : TimeProvider
    {
        private readonly DateTimeOffset _now;

        public FixedTimeProvider(DateTimeOffset now) => _now = now;

        public override DateTimeOffset GetUtcNow() => _now;
    }
}
