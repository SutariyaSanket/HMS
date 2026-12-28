using Hms.Api.Config;
using Hms.Api.Models;
using Hms.Api.Services;
using Microsoft.Extensions.Options;
using Moq;

namespace Hms.Api.Tests.Services;

public class SlotStatusTests
{
    private const string DoctorId = "64b7f9c2a1b2c3d4e5f60101";
    private static readonly DateOnly TestDate = new(2030, 1, 7);
    private static readonly TimeSpan KolkataOffset = TimeSpan.FromMinutes(330);

    private readonly Mock<IAppointmentRepository> _appointments = new();
    private readonly Mock<IHolidayRepository> _holidays = new();
    private readonly Mock<IDoctorScheduleRepository> _schedules = new();

    public SlotStatusTests()
    {
        _appointments
            .Setup(repository => repository.GetByDoctorAndRangeAsync(
                It.IsAny<string>(),
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>()))
            .ReturnsAsync(new List<Appointment>());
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

    private SlotService CreateService(DateTimeOffset? now = null)
    {
        var timeProvider = new FixedTimeProvider(
            now ?? new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero));

        return new SlotService(
            _appointments.Object,
            Options.Create(new ClinicSettings()),
            timeProvider,
            _holidays.Object,
            _schedules.Object);
    }

    private static Doctor CreateDoctor(string? departmentCode = "CAR")
    {
        return new Doctor
        {
            Id = DoctorId,
            UserId = "user-doctor-1",
            DepartmentId = "64b7f9c2a1b2c3d4e5f60100",
            DepartmentCode = departmentCode ?? string.Empty,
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
    }

    private static DateTime Local(string time)
    {
        var parsed = TimeOnly.ParseExact(time, "HH:mm");
        var local = TestDate.ToDateTime(parsed);

        return DateTime.SpecifyKind(local - KolkataOffset, DateTimeKind.Utc);
    }

    private void Book(params Appointment[] appointments)
    {
        _appointments
            .Setup(repository => repository.GetByDoctorAndRangeAsync(
                DoctorId,
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>()))
            .ReturnsAsync(appointments.ToList());
    }

    [Fact]
    public async Task GetSlotsAsync_ReturnsAvailableBookedAndPastStatuses()
    {
        // 09:15 IST on the test date.
        var now = new DateTimeOffset(2030, 1, 7, 3, 45, 0, TimeSpan.Zero);
        Book(new Appointment
        {
            DoctorId = DoctorId,
            StartTime = Local("09:30"),
            EndTime = Local("10:00"),
            Status = AppointmentStatuses.Scheduled
        });

        var slots = await CreateService(now).GetSlotsAsync(CreateDoctor(), TestDate);

        Assert.Equal(4, slots.Count);
        Assert.Equal("Past", slots[0].Status);
        Assert.Equal("Booked", slots[1].Status);
        Assert.Equal("Available", slots[2].Status);
        Assert.Equal("Available", slots[3].Status);
    }

    [Fact]
    public async Task GetSlotsAsync_BlocksAllSlots_OnHoliday()
    {
        _holidays
            .Setup(repository => repository.IsHolidayAsync(TestDate, "CAR"))
            .ReturnsAsync(true);

        var slots = await CreateService().GetSlotsAsync(CreateDoctor(), TestDate);

        Assert.Equal(4, slots.Count);
        Assert.All(slots, slot => Assert.Equal("Blocked", slot.Status));
        Assert.All(slots, slot => Assert.False(string.IsNullOrWhiteSpace(slot.Reason)));
    }

    [Fact]
    public async Task GetSlotsAsync_BlocksAllSlots_WhenDoctorOnLeave()
    {
        _schedules
            .Setup(repository => repository.IsOnLeaveAsync(DoctorId, TestDate))
            .ReturnsAsync(true);

        var slots = await CreateService().GetSlotsAsync(CreateDoctor(), TestDate);

        Assert.Equal(4, slots.Count);
        Assert.All(slots, slot => Assert.Equal("Blocked", slot.Status));
    }

    [Fact]
    public async Task GetSlotsAsync_BlocksAllSlots_WhenDoctorOffDay()
    {
        _schedules
            .Setup(repository => repository.FindAsync(DoctorId, (int)TestDate.DayOfWeek))
            .ReturnsAsync(new DoctorSchedule
            {
                DoctorId = DoctorId,
                DayOfWeek = (int)TestDate.DayOfWeek,
                IsOff = true
            });

        var slots = await CreateService().GetSlotsAsync(CreateDoctor(), TestDate);

        Assert.Equal(4, slots.Count);
        Assert.All(slots, slot => Assert.Equal("Blocked", slot.Status));
    }

    [Fact]
    public async Task InventoryDistinguishesAvailableTimesFromPlacesInASharedSession()
    {
        _schedules.Setup(repository => repository.FindAsync(DoctorId, (int)TestDate.DayOfWeek))
            .ReturnsAsync(new DoctorSchedule
            {
                DoctorId = DoctorId, DayOfWeek = (int)TestDate.DayOfWeek,
                Sessions = [new() { Start = "09:00", End = "11:00", SlotMinutes = 30, MaxPatients = 2 }]
            });
        Book(new Appointment
        {
            DoctorId = DoctorId, StartTime = Local("09:00"), EndTime = Local("09:30"),
            Status = AppointmentStatuses.CheckedIn
        });

        var inventory = await CreateService().InventoryAsync(CreateDoctor(), TestDate);
        Assert.Equal(3, inventory.Slots.Count(x => x.Status == "Available"));
        Assert.Equal(1, inventory.Places);
    }

    [Fact]
    public void ReleaseOnlyPublishesForEligibleFutureBookings()
    {
        var now = Local("08:00");
        var visit = new Appointment { StartTime = now.AddHours(4), EarlierRequestedAt = now };
        EarlierSlotService.Release(visit, now);
        Assert.NotNull(visit.ReleasedSlotKey);
        Assert.Equal(now, visit.ReleasedSlotAt);
        Assert.Null(visit.EarlierRequestedAt);
        Assert.False(EarlierSlotService.Eligible(visit, visit.StartTime));
        visit.NeedsReschedule = true;
        Assert.False(EarlierSlotService.Eligible(visit, now));
        var walkIn = new Appointment { StartTime = visit.StartTime, Type = AppointmentTypes.WalkIn };
        EarlierSlotService.Release(walkIn, now);
        Assert.Null(walkIn.ReleasedSlotKey);
    }

    [Fact]
    public async Task ReschedulingUsesOnePlaceButRetainsTheOriginalTimeUntilTheMove()
    {
        Book(new Appointment
        {
            Id = "moving", DoctorId = DoctorId, Status = AppointmentStatuses.Scheduled,
            StartTime = Local("09:00"), EndTime = Local("09:30")
        });
        _schedules.Setup(repository => repository.FindAsync(DoctorId, (int)TestDate.DayOfWeek))
            .ReturnsAsync(new DoctorSchedule
            {
                DoctorId = DoctorId, DayOfWeek = (int)TestDate.DayOfWeek,
                Sessions = [new() { Start = "09:00", End = "11:00", SlotMinutes = 30, MaxPatients = 1 }]
            });

        var service = CreateService();
        var moving = await service.GetSlotsAsync(CreateDoctor(), TestDate, "moving");
        Assert.Equal("Booked", moving[0].Status);
        Assert.All(moving.Skip(1), slot => Assert.Equal("Available", slot.Status));
        var fresh = await service.GetSlotsAsync(CreateDoctor(), TestDate);
        Assert.DoesNotContain(fresh, slot => slot.Status == "Available");
    }

    [Fact]
    public async Task GetSlotsAsync_BlocksRemainingSlots_WhenSessionCapacityReached()
    {
        Book(new Appointment
        {
            DoctorId = DoctorId,
            StartTime = Local("09:00"),
            EndTime = Local("09:30"),
            Status = AppointmentStatuses.Completed
        });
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

        var slots = await CreateService().GetSlotsAsync(CreateDoctor(), TestDate);

        Assert.Equal("Booked", slots[0].Status);
        Assert.All(slots.Skip(1), slot =>
        {
            Assert.Equal("Blocked", slot.Status);
            Assert.Equal("Session capacity reached.", slot.Reason);
        });
    }

    [Fact]
    public async Task GetSlotsAsync_EmergencyDepartment_BypassesHolidayAndLeaveBlocking()
    {
        _holidays
            .Setup(repository => repository.IsHolidayAsync(TestDate, "EMR"))
            .ReturnsAsync(true);
        _schedules
            .Setup(repository => repository.IsOnLeaveAsync(DoctorId, TestDate))
            .ReturnsAsync(true);

        var slots = await CreateService().GetSlotsAsync(CreateDoctor("EMR"), TestDate);

        Assert.Equal(4, slots.Count);
        Assert.All(slots, slot => Assert.Equal("Available", slot.Status));
    }

    [Fact]
    public void ClinicDayBoundaryIsHalfOpenAtKolkataMidnight()
    {
        var slots = CreateService();
        var (start, end) = slots.GetUtcDayRange(TestDate);
        Assert.Equal(new DateTime(2030, 1, 6, 18, 30, 0, DateTimeKind.Utc), start);
        Assert.Equal(TestDate.AddDays(-1), slots.GetClinicDate(start.AddTicks(-1)));
        Assert.Equal(TestDate, slots.GetClinicDate(start));
        Assert.Equal(TestDate, slots.GetClinicDate(end.AddTicks(-1)));
        Assert.Equal(TestDate.AddDays(1), slots.GetClinicDate(end));
    }

    [Fact]
    public async Task AvailabilityUsesSessionDurationAndAdvanceBookingWindow()
    {
        var service = CreateService(new DateTimeOffset(2030, 1, 7, 3, 15, 0, TimeSpan.Zero));
        var doctor = CreateDoctor();
        doctor.Availability =
        [
            new() { DayOfWeek = 1, StartTime = "09:00", EndTime = "09:30", SlotMinutes = 15 },
            new() { DayOfWeek = 1, StartTime = "09:30", EndTime = "10:00", SlotMinutes = 10 }
        ];
        var slots = await service.GetSlotsAsync(doctor, TestDate);
        Assert.Equal(5, slots.Count);
        Assert.Equal("Blocked", slots[0].Status);
        Assert.Equal("Available", slots[1].Status);
        Assert.Equal(TimeSpan.FromMinutes(10), slots[2].EndTime - slots[2].StartTime);
        Assert.All(slots, s => Assert.Equal(s.EndTime, service.SlotEnd(doctor, s.StartTime)));
        doctor.IsActive = false;
        Assert.All(await service.GetSlotsAsync(doctor, TestDate), s => Assert.Equal("Blocked", s.Status));
    }

    private sealed class FixedTimeProvider : TimeProvider
    {
        private readonly DateTimeOffset _now;

        public FixedTimeProvider(DateTimeOffset now) => _now = now;

        public override DateTimeOffset GetUtcNow() => _now;
    }
}
