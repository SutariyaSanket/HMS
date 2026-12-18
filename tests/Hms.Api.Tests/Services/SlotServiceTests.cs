using Hms.Api.Config;
using Hms.Api.Dtos;
using Hms.Api.Models;
using Hms.Api.Services;
using Microsoft.Extensions.Options;
using Moq;

namespace Hms.Api.Tests.Services;

public class SlotServiceTests
{
    private const string DoctorId = "64b7f9c2a1b2c3d4e5f60101";

    private static readonly DateOnly TestDate = new(2030, 1, 7);
    private static readonly TimeSpan KolkataOffset = TimeSpan.FromMinutes(330);

    private readonly Mock<IAppointmentRepository> _appointments = new();

    public SlotServiceTests()
    {
        _appointments
            .Setup(repository => repository.GetByDoctorAndRangeAsync(
                It.IsAny<string>(),
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>()))
            .ReturnsAsync(new List<Appointment>());
    }

    private SlotService CreateService(
        DateTimeOffset? now = null,
        string timeZone = "Asia/Kolkata")
    {
        return new SlotService(
            _appointments.Object,
            Options.Create(new ClinicSettings { TimeZone = timeZone }),
            new FixedTimeProvider(now ?? new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero)));
    }

    private static Doctor CreateDoctor(
        string start = "09:00",
        string end = "11:00",
        int slotMinutes = 30,
        int? dayOfWeek = null)
    {
        return new Doctor
        {
            Id = DoctorId,
            UserId = "user-doctor-1",
            DepartmentId = "64b7f9c2a1b2c3d4e5f60100",
            Specialization = "Cardiology",
            Qualification = "MD",
            ConsultationFee = 500,
            SlotMinutes = slotMinutes,
            Availability = new List<AvailabilitySlot>
            {
                new()
                {
                    DayOfWeek = dayOfWeek ?? (int)TestDate.DayOfWeek,
                    StartTime = start,
                    EndTime = end
                }
            }
        };
    }

    private void Book(params (string Start, string End)[] ranges)
    {
        var appointments = ranges
            .Select(range => new Appointment
            {
                DoctorId = DoctorId,
                StartTime = ClinicTimeToUtc(range.Start, KolkataOffset),
                EndTime = ClinicTimeToUtc(range.End, KolkataOffset),
                Status = AppointmentStatuses.Scheduled
            })
            .ToList();

        _appointments
            .Setup(repository => repository.GetByDoctorAndRangeAsync(
                DoctorId,
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>()))
            .ReturnsAsync(appointments);
    }

    private void ReturnAppointments(params Appointment[] appointments)
    {
        _appointments
            .Setup(repository => repository.GetByDoctorAndRangeAsync(
                DoctorId,
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>()))
            .ReturnsAsync(appointments.ToList());
    }

    private static DateTime ClinicTimeToUtc(string time, TimeSpan offset)
    {
        var parsed = TimeOnly.ParseExact(time, "HH:mm");
        var local = TestDate.ToDateTime(parsed);

        return DateTime.SpecifyKind(local - offset, DateTimeKind.Utc);
    }

    private static DateTime Local(string time) => ClinicTimeToUtc(time, KolkataOffset);

    [Fact]
    public async Task GetFreeSlotsAsync_ReturnsAllSlots_ForNormalDay()
    {
        var slots = await CreateService().GetFreeSlotsAsync(CreateDoctor(), TestDate);

        Assert.Equal(4, slots.Count);
        Assert.Equal(Local("09:00"), slots[0].StartTime);
        Assert.Equal(Local("09:30"), slots[0].EndTime);
        Assert.Equal(Local("10:30"), slots[3].StartTime);
        Assert.Equal(Local("11:00"), slots[3].EndTime);
    }

    [Fact]
    public async Task GetFreeSlotsAsync_ConvertsClinicWallClockToUtc()
    {
        var slots = await CreateService().GetFreeSlotsAsync(CreateDoctor(), TestDate);

        Assert.All(slots, slot =>
        {
            Assert.Equal(DateTimeKind.Utc, slot.StartTime.Kind);
            Assert.Equal(DateTimeKind.Utc, slot.EndTime.Kind);
        });

        Assert.Equal(new TimeSpan(3, 30, 0), slots[0].StartTime.TimeOfDay);
    }

    [Fact]
    public async Task GetFreeSlotsAsync_ConvertsUsingDstAwareZone()
    {
        // New York is UTC-4 in July (DST) and UTC-5 in January (standard time).
        var summer = new DateOnly(2030, 7, 8);
        var winter = new DateOnly(2030, 1, 8);

        var summerDoctor = CreateDoctor(dayOfWeek: (int)summer.DayOfWeek);
        var winterDoctor = CreateDoctor(dayOfWeek: (int)winter.DayOfWeek);

        var summerSlots = await CreateService(timeZone: "America/New_York")
            .GetFreeSlotsAsync(summerDoctor, summer);
        var winterSlots = await CreateService(timeZone: "America/New_York")
            .GetFreeSlotsAsync(winterDoctor, winter);

        Assert.Equal(new TimeSpan(13, 0, 0), summerSlots[0].StartTime.TimeOfDay);
        Assert.Equal(new TimeSpan(14, 0, 0), winterSlots[0].StartTime.TimeOfDay);
    }

    [Fact]
    public async Task GetFreeSlotsAsync_ReturnsEmpty_WhenDoctorHasNoAvailabilityThatDay()
    {
        var otherDay = ((int)TestDate.DayOfWeek + 3) % 7;

        var slots = await CreateService().GetFreeSlotsAsync(
            CreateDoctor(dayOfWeek: otherDay),
            TestDate);

        Assert.Empty(slots);
        _appointments.Verify(
            repository => repository.GetByDoctorAndRangeAsync(
                It.IsAny<string>(),
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>()),
            Times.Never);
    }

    [Fact]
    public async Task GetFreeSlotsAsync_ReturnsEmpty_WhenDayIsFullyBooked()
    {
        Book(("09:00", "09:30"), ("09:30", "10:00"), ("10:00", "10:30"), ("10:30", "11:00"));

        var slots = await CreateService().GetFreeSlotsAsync(CreateDoctor(), TestDate);

        Assert.Empty(slots);
    }

    [Fact]
    public async Task GetFreeSlotsAsync_ReturnsSlot_WhenAppointmentWasCancelled()
    {
        // Cancelled appointments are filtered by the repository, so only the booked
        // ranges reach the slot service.
        Book(("09:00", "09:30"), ("09:30", "10:00"), ("10:00", "10:30"));

        var slots = await CreateService().GetFreeSlotsAsync(CreateDoctor(), TestDate);

        Assert.Single(slots);
        Assert.Equal(Local("10:30"), slots[0].StartTime);
    }

    [Fact]
    public async Task GetFreeSlotsAsync_FreesSlot_WhenCancelledAppointmentIsReturned()
    {
        ReturnAppointments(
            new Appointment
            {
                DoctorId = DoctorId,
                StartTime = Local("09:00"),
                EndTime = Local("09:30"),
                Status = AppointmentStatuses.Cancelled
            },
            new Appointment
            {
                DoctorId = DoctorId,
                StartTime = Local("09:30"),
                EndTime = Local("10:00"),
                Status = AppointmentStatuses.Scheduled
            });

        var slots = await CreateService().GetFreeSlotsAsync(CreateDoctor(), TestDate);

        Assert.Equal(3, slots.Count);
        Assert.Equal(Local("09:00"), slots[0].StartTime);
        Assert.Equal(Local("10:00"), slots[1].StartTime);
    }

    [Fact]
    public void ComputeFreeSlots_IsPureAndHandlesAllSlotCases()
    {
        var normal = SlotService.ComputeFreeSlots(
            CreateDoctor(),
            TestDate,
            Array.Empty<Appointment>(),
            new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata"));

        Assert.Equal(4, normal.Count);

        var noAvailability = SlotService.ComputeFreeSlots(
            CreateDoctor(dayOfWeek: ((int)TestDate.DayOfWeek + 1) % 7),
            TestDate,
            Array.Empty<Appointment>(),
            new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata"));

        Assert.Empty(noAvailability);

        var uneven = SlotService.ComputeFreeSlots(
            CreateDoctor(start: "09:00", end: "10:10", slotMinutes: 30),
            TestDate,
            Array.Empty<Appointment>(),
            new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata"));

        Assert.Equal(2, uneven.Count);

        var cancelled = SlotService.ComputeFreeSlots(
            CreateDoctor(),
            TestDate,
            new[]
            {
                new Appointment
                {
                    DoctorId = DoctorId,
                    StartTime = Local("09:00"),
                    EndTime = Local("09:30"),
                    Status = AppointmentStatuses.Cancelled
                }
            },
            new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata"));

        Assert.Equal(4, cancelled.Count);
    }

    [Fact]
    public async Task GetFreeSlotsAsync_ExcludesPastSlots()
    {
        // 10:15 clinic time: the 09:00, 09:30 and 10:00 slots have already started.
        var now = new DateTimeOffset(Local("10:15"));

        var slots = await CreateService(now).GetFreeSlotsAsync(CreateDoctor(), TestDate);

        Assert.Single(slots);
        Assert.Equal(Local("10:30"), slots[0].StartTime);
    }

    [Fact]
    public async Task GetFreeSlotsAsync_ExcludesSlotStartingExactlyNow()
    {
        // A slot that is starting right now can no longer be booked.
        var now = new DateTimeOffset(Local("10:00"));

        var slots = await CreateService(now).GetFreeSlotsAsync(CreateDoctor(), TestDate);

        Assert.Single(slots);
        Assert.Equal(Local("10:30"), slots[0].StartTime);
    }

    [Fact]
    public async Task GetFreeSlotsAsync_ProducesExactFitSlotAtWindowBoundary()
    {
        var doctor = CreateDoctor(start: "09:00", end: "10:00", slotMinutes: 30);

        var slots = await CreateService().GetFreeSlotsAsync(doctor, TestDate);

        Assert.Equal(2, slots.Count);
        Assert.Equal(Local("10:00"), slots[1].EndTime);
        Assert.DoesNotContain(slots, slot => slot.EndTime > Local("10:00"));
    }

    [Fact]
    public async Task GetFreeSlotsAsync_DropsPartialSlotThatWouldPassWindowEnd()
    {
        var doctor = CreateDoctor(start: "09:00", end: "10:10", slotMinutes: 30);

        var slots = await CreateService().GetFreeSlotsAsync(doctor, TestDate);

        Assert.Equal(2, slots.Count);
        Assert.Equal(Local("09:30"), slots[1].StartTime);
    }

    [Fact]
    public async Task GetFreeSlotsAsync_BlocksSlotsThatOverlapPartially()
    {
        // 09:15-09:45 overlaps 09:00-09:30 and 09:30-10:00.
        Book(("09:15", "09:45"));

        var slots = await CreateService().GetFreeSlotsAsync(CreateDoctor(), TestDate);

        Assert.Equal(2, slots.Count);
        Assert.Equal(Local("10:00"), slots[0].StartTime);
    }

    [Fact]
    public async Task GetFreeSlotsAsync_KeepsAdjacentSlots()
    {
        // An appointment ending at 09:30 does not block the 09:30 slot.
        Book(("09:00", "09:30"));

        var slots = await CreateService().GetFreeSlotsAsync(CreateDoctor(), TestDate);

        Assert.Equal(3, slots.Count);
        Assert.Equal(Local("09:30"), slots[0].StartTime);
    }

    [Fact]
    public async Task GetFreeSlotsAsync_QueriesOnlyNonCancelledRangeOfTheDay()
    {
        await CreateService().GetFreeSlotsAsync(CreateDoctor(), TestDate);

        _appointments.Verify(
            repository => repository.GetByDoctorAndRangeAsync(
                DoctorId,
                DateTime.SpecifyKind(TestDate.ToDateTime(TimeOnly.MinValue) - KolkataOffset, DateTimeKind.Utc),
                DateTime.SpecifyKind(TestDate.AddDays(1).ToDateTime(TimeOnly.MinValue) - KolkataOffset, DateTimeKind.Utc)),
            Times.Once);
    }

    [Fact]
    public void Constructor_Throws_WhenConfiguredTimeZoneIsUnknown()
    {
        Assert.Throws<InvalidOperationException>(() => CreateService(timeZone: "Not/AZone"));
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
