using Hms.Api.Config;
using Hms.Api.Dtos;
using Hms.Api.Middleware;
using Hms.Api.Models;
using Hms.Api.Services;
using Microsoft.Extensions.Options;
using Moq;

namespace Hms.Api.Tests.Services;

public class DoctorServiceTests
{
    private const string DepartmentId = "64b7f9c2a1b2c3d4e5f60200";
    private const string DoctorId = "64b7f9c2a1b2c3d4e5f60101";
    private const string DoctorUserId = "64b7f9c2a1b2c3d4e5f60300";

    private static readonly DateOnly TestDate = new(2030, 1, 7);

    private readonly Mock<IDoctorRepository> _doctors = new();
    private readonly Mock<IDepartmentRepository> _departments = new();
    private readonly Mock<IUserRepository> _users = new();
    private readonly Mock<IPasswordHasher> _hasher = new();
    private readonly Mock<IAppointmentRepository> _appointments = new();

    public DoctorServiceTests()
    {
        _hasher.Setup(hasher => hasher.Hash(It.IsAny<string>())).Returns("bcrypt-hash");
        _appointments
            .Setup(repository => repository.GetByDoctorAndRangeAsync(
                It.IsAny<string>(),
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>()))
            .ReturnsAsync(new List<Appointment>());

        _departments
            .Setup(repository => repository.FindByIdAsync(DepartmentId))
            .ReturnsAsync(new Department { Id = DepartmentId, Name = "Cardiology" });
    }

    private DoctorService CreateService()
    {
        var userService = new UserService(_users.Object, _hasher.Object);
        var slotService = new SlotService(
            _appointments.Object,
            Options.Create(new ClinicSettings()),
            new FixedTimeProvider(new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero)));

        return new DoctorService(
            _doctors.Object,
            _departments.Object,
            _users.Object,
            userService,
            slotService);
    }

    private static CurrentUser Admin() => new("64b7f9c2a1b2c3d4e5f6ffff", Roles.Admin);

    private static CreateDoctorRequest CreateRequest(
        List<AvailabilityDto>? availability = null,
        string email = "doctor@hms.local")
    {
        return new CreateDoctorRequest
        {
            Email = email,
            Password = "Doctor@12345",
            FullName = "Dr Aarav Sharma",
            DepartmentId = DepartmentId,
            Specialization = "Cardiology",
            Qualification = "MD",
            ConsultationFee = 500,
            SlotMinutes = 30,
            Availability = availability ?? new List<AvailabilityDto>
            {
                new() { DayOfWeek = 1, StartTime = "09:00", EndTime = "12:00" }
            }
        };
    }

    private static Doctor ExistingDoctor()
    {
        return new Doctor
        {
            Id = DoctorId,
            UserId = DoctorUserId,
            DepartmentId = DepartmentId,
            Specialization = "Cardiology",
            Qualification = "MD",
            ConsultationFee = 500,
            SlotMinutes = 30,
            Availability = new List<AvailabilitySlot>
            {
                new() { DayOfWeek = (int)TestDate.DayOfWeek, StartTime = "09:00", EndTime = "10:00" }
            }
        };
    }

    [Fact]
    public async Task CreateAsync_CreatesLinkedUserWithDoctorRole()
    {
        User? insertedUser = null;
        _users
            .Setup(repository => repository.InsertAsync(It.IsAny<User>()))
            .Callback<User>(user => insertedUser = user)
            .Returns(Task.CompletedTask);

        var result = await CreateService().CreateAsync(Admin(), CreateRequest(email: " Doctor@HMS.local "));

        Assert.NotNull(insertedUser);
        Assert.Equal("doctor@hms.local", insertedUser!.Email);
        Assert.Equal(Roles.Doctor, insertedUser.Role);
        Assert.Equal("bcrypt-hash", insertedUser.PasswordHash);
        Assert.Equal(insertedUser.Id, result.UserId);
        Assert.Equal("Dr Aarav Sharma", result.FullName);
        Assert.Equal("Cardiology", result.DepartmentName);
        _doctors.Verify(repository => repository.InsertAsync(It.IsAny<Doctor>()), Times.Once);
    }

    [Fact]
    public async Task CreateAsync_RemovesUser_WhenDoctorInsertFails()
    {
        User? insertedUser = null;
        _users
            .Setup(repository => repository.InsertAsync(It.IsAny<User>()))
            .Callback<User>(user => insertedUser = user)
            .Returns(Task.CompletedTask);
        _doctors
            .Setup(repository => repository.InsertAsync(It.IsAny<Doctor>()))
            .ThrowsAsync(new InvalidOperationException("insert failed"));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => CreateService().CreateAsync(Admin(), CreateRequest()));

        Assert.NotNull(insertedUser);
        _users.Verify(repository => repository.DeleteAsync(insertedUser!.Id), Times.Once);
    }

    [Fact]
    public async Task CreateAsync_ThrowsConflict_WhenEmailAlreadyExists()
    {
        _users
            .Setup(repository => repository.FindByEmailAsync("doctor@hms.local"))
            .ReturnsAsync(new User { Id = DoctorUserId, Email = "doctor@hms.local" });

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().CreateAsync(Admin(), CreateRequest()));

        Assert.Equal(409, exception.StatusCode);
        _users.Verify(repository => repository.InsertAsync(It.IsAny<User>()), Times.Never);
        _doctors.Verify(repository => repository.InsertAsync(It.IsAny<Doctor>()), Times.Never);
    }

    [Fact]
    public async Task CreateAsync_ThrowsValidation_WhenDepartmentMissing()
    {
        var request = CreateRequest();
        request.DepartmentId = "64b7f9c2a1b2c3d4e5f60999";

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().CreateAsync(Admin(), request));

        Assert.Equal(400, exception.StatusCode);
        Assert.Equal("VALIDATION_ERROR", exception.Code);
        _users.Verify(repository => repository.InsertAsync(It.IsAny<User>()), Times.Never);
    }

    [Fact]
    public async Task CreateAsync_ThrowsValidation_WhenDepartmentIdIsNotAnObjectId()
    {
        var request = CreateRequest();
        request.DepartmentId = "nope";

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().CreateAsync(Admin(), request));

        Assert.Equal(400, exception.StatusCode);
    }

    [Fact]
    public async Task CreateAsync_ThrowsForbidden_ForNonAdmin()
    {
        var receptionist = new CurrentUser(DoctorUserId, Roles.Receptionist);

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().CreateAsync(receptionist, CreateRequest()));

        Assert.Equal(403, exception.StatusCode);
        _doctors.Verify(repository => repository.InsertAsync(It.IsAny<Doctor>()), Times.Never);
    }

    [Theory]
    [InlineData(1, "12:00", "09:00")]   // start after end
    [InlineData(1, "09:00", "09:00")]   // zero length
    [InlineData(1, "9:00", "12:00")]    // not HH:mm
    [InlineData(1, "09:00", "09:60")]   // invalid minute
    public async Task CreateAsync_ThrowsValidation_ForMalformedAvailability(
        int dayOfWeek,
        string start,
        string end)
    {
        var request = CreateRequest(new List<AvailabilityDto>
        {
            new() { DayOfWeek = dayOfWeek, StartTime = start, EndTime = end }
        });

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().CreateAsync(Admin(), request));

        Assert.Equal(400, exception.StatusCode);
        _users.Verify(repository => repository.InsertAsync(It.IsAny<User>()), Times.Never);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(7)]
    public async Task CreateAsync_ThrowsValidation_WhenDayOfWeekOutOfRange(int dayOfWeek)
    {
        var request = CreateRequest(new List<AvailabilityDto>
        {
            new() { DayOfWeek = dayOfWeek, StartTime = "09:00", EndTime = "12:00" }
        });

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().CreateAsync(Admin(), request));

        Assert.Equal(400, exception.StatusCode);
    }

    [Fact]
    public async Task CreateAsync_ThrowsValidation_WhenRangesOverlapOnSameDay()
    {
        var request = CreateRequest(new List<AvailabilityDto>
        {
            new() { DayOfWeek = 1, StartTime = "09:00", EndTime = "12:00" },
            new() { DayOfWeek = 1, StartTime = "11:30", EndTime = "14:00" }
        });

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().CreateAsync(Admin(), request));

        Assert.Equal(400, exception.StatusCode);
        Assert.Contains("overlap", exception.Message, StringComparison.OrdinalIgnoreCase);
        _doctors.Verify(repository => repository.InsertAsync(It.IsAny<Doctor>()), Times.Never);
    }

    [Fact]
    public async Task CreateAsync_AllowsAdjacentRangesAndDifferentDays()
    {
        var request = CreateRequest(new List<AvailabilityDto>
        {
            new() { DayOfWeek = 1, StartTime = "09:00", EndTime = "12:00" },
            new() { DayOfWeek = 1, StartTime = "12:00", EndTime = "14:00" },
            new() { DayOfWeek = 2, StartTime = "09:00", EndTime = "12:00" }
        });

        var result = await CreateService().CreateAsync(Admin(), request);

        Assert.Equal(3, result.Availability.Count);
        _doctors.Verify(repository => repository.InsertAsync(It.IsAny<Doctor>()), Times.Once);
    }

    [Fact]
    public async Task UpdateAsync_ThrowsValidation_AndDoesNotSave_WhenAvailabilityOverlaps()
    {
        _doctors.Setup(repository => repository.FindByIdAsync(DoctorId)).ReturnsAsync(ExistingDoctor());

        var request = new UpdateDoctorRequest
        {
            DepartmentId = DepartmentId,
            Specialization = "Cardiology",
            Qualification = "MD",
            ConsultationFee = 500,
            SlotMinutes = 30,
            Availability = new List<AvailabilityDto>
            {
                new() { DayOfWeek = 1, StartTime = "09:00", EndTime = "12:00" },
                new() { DayOfWeek = 1, StartTime = "10:00", EndTime = "11:00" }
            }
        };

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().UpdateAsync(Admin(), DoctorId, request));

        Assert.Equal(400, exception.StatusCode);
        _doctors.Verify(repository => repository.UpdateAsync(It.IsAny<Doctor>()), Times.Never);
    }

    [Fact]
    public async Task GetSlotsAsync_ReturnsFreeSlots_ForKnownDay()
    {
        _doctors.Setup(repository => repository.FindByIdAsync(DoctorId)).ReturnsAsync(ExistingDoctor());

        var slots = await CreateService().GetSlotsAsync(DoctorId, "2030-01-07");

        Assert.Equal(2, slots.Count);
        Assert.Equal(new TimeSpan(3, 30, 0), slots[0].StartTime.TimeOfDay);
        Assert.Equal(new TimeSpan(4, 0, 0), slots[1].StartTime.TimeOfDay);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("07-01-2030")]
    [InlineData("2030-13-01")]
    [InlineData("2030-01-32")]
    public async Task GetSlotsAsync_ThrowsValidation_ForMissingOrInvalidDate(string? date)
    {
        _doctors.Setup(repository => repository.FindByIdAsync(DoctorId)).ReturnsAsync(ExistingDoctor());

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().GetSlotsAsync(DoctorId, date));

        Assert.Equal(400, exception.StatusCode);
        Assert.Equal("VALIDATION_ERROR", exception.Code);
    }

    [Fact]
    public async Task GetSlotsAsync_ThrowsNotFound_ForInvalidId()
    {
        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().GetSlotsAsync("not-an-id", "2030-01-07"));

        Assert.Equal(404, exception.StatusCode);
    }

    [Fact]
    public async Task GetSlotsAsync_ThrowsNotFound_WhenDoctorMissing()
    {
        _doctors.Setup(repository => repository.FindByIdAsync(DoctorId)).ReturnsAsync((Doctor?)null);

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().GetSlotsAsync(DoctorId, "2030-01-07"));

        Assert.Equal(404, exception.StatusCode);
    }

    [Fact]
    public async Task ListAsync_ClampsPagingAndPassesFilters()
    {
        _doctors
            .Setup(repository => repository.ListAsync(DepartmentId, "card", It.IsAny<int>(), It.IsAny<int>()))
            .ReturnsAsync(new List<Doctor>());

        var result = await CreateService().ListAsync(DepartmentId, 0, 500, "card");

        Assert.Equal(1, result.Page);
        Assert.Equal(50, result.PageSize);
        _doctors.Verify(repository => repository.ListAsync(DepartmentId, "card", 0, 50), Times.Once);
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
