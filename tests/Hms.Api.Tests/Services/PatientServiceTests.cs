using Hms.Api.Dtos;
using Hms.Api.Middleware;
using Hms.Api.Models;
using Hms.Api.Services;
using Moq;

namespace Hms.Api.Tests.Services;

public class PatientServiceTests
{
    private const string PatientUserId = "user-patient-1";
    private const string OtherPatientId = "64b7f9c2a1b2c3d4e5f60102";

    private readonly Mock<IPatientRepository> _repository = new(MockBehavior.Strict);

    private PatientService CreateService() => new(_repository.Object);

    private static Patient OwnPatient() => new()
    {
        Id = "64b7f9c2a1b2c3d4e5f60101",
        UserId = PatientUserId,
        FullName = "Priya Nair",
        DateOfBirth = new DateTime(1995, 4, 12, 0, 0, 0, DateTimeKind.Utc),
        Gender = "Female",
        Phone = "9876543210",
        Address = "12 Main St"
    };

    private static Patient OtherPatient() => new()
    {
        Id = OtherPatientId,
        UserId = null,
        FullName = "Arjun Mehta",
        DateOfBirth = new DateTime(1980, 1, 1, 0, 0, 0, DateTimeKind.Utc),
        Gender = "Male",
        Phone = "9000000000"
    };

    private static CreatePatientRequest NewPatientRequest() => new()
    {
        FullName = "Kavya Iyer",
        DateOfBirth = new DateTime(1990, 7, 20),
        Gender = "Female",
        Phone = "9812345678",
        Address = "5 Side Rd"
    };

    private static UpdatePatientRequest UpdateRequest() => new()
    {
        FullName = "Priya Sharma",
        DateOfBirth = new DateTime(1995, 4, 12),
        Gender = "Female",
        Phone = "9876500000"
    };

    private static CurrentUser PatientUser() => new(PatientUserId, Roles.Patient);

    private static CurrentUser StaffUser(string role) => new("staff-user-1", role);

    [Fact]
    public async Task ListAsync_ThrowsForbidden_ForPatientRole()
    {
        var service = CreateService();

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => service.ListAsync(PatientUser(), 1, 20, null));

        Assert.Equal(403, exception.StatusCode);
        Assert.Equal("FORBIDDEN", exception.Code);
    }

    [Fact]
    public async Task ListAsync_ClampsPageAndPageSize()
    {
        _repository
            .Setup(repository => repository.CountAsync(It.IsAny<string?>()))
            .ReturnsAsync(0);
        _repository
            .Setup(repository => repository.ListAsync(It.IsAny<string?>(), 0, 50))
            .ReturnsAsync(new List<Patient>());

        var service = CreateService();

        var result = await service.ListAsync(StaffUser(Roles.Admin), 0, 500, null);

        Assert.Equal(1, result.Page);
        Assert.Equal(50, result.PageSize);
        _repository.Verify(
            repository => repository.ListAsync(It.IsAny<string?>(), 0, 50),
            Times.Once);
    }

    [Fact]
    public async Task ListAsync_PassesSearchAndPagingToRepository()
    {
        _repository
            .Setup(repository => repository.CountAsync("9876"))
            .ReturnsAsync(1);
        _repository
            .Setup(repository => repository.ListAsync("9876", 20, 20))
            .ReturnsAsync(new List<Patient> { OwnPatient() });

        var service = CreateService();

        var result = await service.ListAsync(StaffUser(Roles.Doctor), 2, 20, "9876");

        Assert.Equal(1, result.Total);
        Assert.Single(result.Items);
        Assert.Equal(2, result.Page);
        _repository.Verify(repository => repository.ListAsync("9876", 20, 20), Times.Once);
    }

    [Fact]
    public async Task GetOwnAsync_ReturnsLinkedRecord_ForPatient()
    {
        _repository
            .Setup(repository => repository.FindByUserIdAsync(PatientUserId))
            .ReturnsAsync(OwnPatient());

        var service = CreateService();

        var result = await service.GetOwnAsync(PatientUser());

        Assert.Equal("Priya Nair", result.FullName);
    }

    [Fact]
    public async Task GetOwnAsync_ThrowsNotFound_WhenPatientHasNoLinkedRecord()
    {
        _repository
            .Setup(repository => repository.FindByUserIdAsync(PatientUserId))
            .ReturnsAsync((Patient?)null);

        var service = CreateService();

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => service.GetOwnAsync(PatientUser()));

        Assert.Equal(404, exception.StatusCode);
    }

    [Fact]
    public async Task GetByIdAsync_ReturnsOwnRecord_ForPatient()
    {
        var patient = OwnPatient();
        _repository
            .Setup(repository => repository.FindByUserIdAsync(PatientUserId))
            .ReturnsAsync(patient);

        var service = CreateService();

        var result = await service.GetByIdAsync(PatientUser(), patient.Id);

        Assert.Equal(patient.Id, result.Id);
        Assert.Equal("Priya Nair", result.FullName);
    }

    [Fact]
    public async Task GetByIdAsync_ThrowsForbidden_WhenPatientRequestsAnotherRecord()
    {
        _repository
            .Setup(repository => repository.FindByUserIdAsync(PatientUserId))
            .ReturnsAsync(OwnPatient());

        var service = CreateService();

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => service.GetByIdAsync(PatientUser(), OtherPatientId));

        Assert.Equal(403, exception.StatusCode);
    }

    [Fact]
    public async Task GetByIdAsync_ThrowsNotFound_WhenPatientHasNoLinkedRecord()
    {
        _repository
            .Setup(repository => repository.FindByUserIdAsync(PatientUserId))
            .ReturnsAsync((Patient?)null);

        var service = CreateService();

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => service.GetByIdAsync(PatientUser(), OtherPatientId));

        Assert.Equal(404, exception.StatusCode);
        Assert.Equal("NOT_FOUND", exception.Code);
    }

    [Fact]
    public async Task GetByIdAsync_AllowsStaffToReadAnyPatient()
    {
        _repository
            .Setup(repository => repository.FindByIdAsync(OtherPatientId))
            .ReturnsAsync(OtherPatient());

        var service = CreateService();

        var result = await service.GetByIdAsync(StaffUser(Roles.Doctor), OtherPatientId);

        Assert.Equal("Arjun Mehta", result.FullName);
    }

    [Fact]
    public async Task GetByIdAsync_ThrowsNotFound_ForInvalidObjectId()
    {
        var service = CreateService();

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => service.GetByIdAsync(StaffUser(Roles.Admin), "not-an-object-id"));

        Assert.Equal(404, exception.StatusCode);
        _repository.Verify(
            repository => repository.FindByIdAsync(It.IsAny<string>()),
            Times.Never);
    }

    [Fact]
    public async Task GetByIdAsync_ThrowsNotFound_WhenPatientDoesNotExist()
    {
        _repository
            .Setup(repository => repository.FindByIdAsync(OtherPatientId))
            .ReturnsAsync((Patient?)null);

        var service = CreateService();

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => service.GetByIdAsync(StaffUser(Roles.Receptionist), OtherPatientId));

        Assert.Equal(404, exception.StatusCode);
    }

    [Fact]
    public async Task UpdateAsync_ThrowsForbidden_ForDoctor()
    {
        var service = CreateService();

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => service.UpdateAsync(StaffUser(Roles.Doctor), OtherPatientId, UpdateRequest()));

        Assert.Equal(403, exception.StatusCode);
        _repository.Verify(
            repository => repository.UpdateAsync(It.IsAny<Patient>()),
            Times.Never);
    }

    [Fact]
    public async Task UpdateAsync_PatientCanUpdateOwnRecord_WithoutChangingUserId()
    {
        var patient = OwnPatient();
        _repository
            .Setup(repository => repository.FindByUserIdAsync(PatientUserId))
            .ReturnsAsync(patient);
        _repository
            .Setup(repository => repository.UpdateAsync(It.IsAny<Patient>()))
            .Returns(Task.CompletedTask);

        var service = CreateService();

        var result = await service.UpdateAsync(PatientUser(), patient.Id, UpdateRequest());

        Assert.Equal(PatientUserId, result.UserId);
        Assert.Equal("Priya Sharma", result.FullName);
        Assert.Equal("9876500000", result.Phone);
    }

    [Fact]
    public async Task UpdateAsync_ThrowsForbidden_WhenPatientUpdatesAnotherRecord()
    {
        _repository
            .Setup(repository => repository.FindByUserIdAsync(PatientUserId))
            .ReturnsAsync(OwnPatient());

        var service = CreateService();

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => service.UpdateAsync(PatientUser(), OtherPatientId, UpdateRequest()));

        Assert.Equal(403, exception.StatusCode);
    }

    [Fact]
    public async Task CreateAsync_StoresWalkInPatientWithoutUserId()
    {
        _repository.Setup(repository => repository.PossibleDuplicateAsync("9812345678", It.IsAny<DateTime>()))
            .ReturnsAsync(false);
        _repository
            .Setup(repository => repository.InsertAsync(It.IsAny<Patient>()))
            .Returns(Task.CompletedTask);

        var service = CreateService();

        var result = await service.CreateAsync(
            StaffUser(Roles.Receptionist),
            NewPatientRequest());

        Assert.Null(result.UserId);
        Assert.Equal("Kavya Iyer", result.FullName);
        _repository.Verify(
            repository => repository.InsertAsync(It.Is<Patient>(patient => patient.UserId == null)),
            Times.Once);
    }

    [Fact]
    public async Task CreateAsync_ThrowsForbidden_ForPatientRole()
    {
        var service = CreateService();

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => service.CreateAsync(PatientUser(), NewPatientRequest()));

        Assert.Equal(403, exception.StatusCode);
    }

    [Fact]
    public async Task CreateAsync_ThrowsValidation_WhenDateOfBirthIsInTheFuture()
    {
        var request = NewPatientRequest();
        request.DateOfBirth = DateTime.UtcNow.Date.AddDays(1);

        var service = CreateService();

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => service.CreateAsync(StaffUser(Roles.Admin), request));

        Assert.Equal(400, exception.StatusCode);
        Assert.Equal("VALIDATION_ERROR", exception.Code);
    }

    [Fact]
    public async Task DeleteAsync_ThrowsForbidden_ForReceptionist()
    {
        var service = CreateService();

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => service.DeleteAsync(StaffUser(Roles.Receptionist), OtherPatientId));

        Assert.Equal(403, exception.StatusCode);
    }

    [Fact]
    public async Task DeleteAsync_ThrowsNotFound_ForInvalidId()
    {
        var service = CreateService();

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => service.DeleteAsync(StaffUser(Roles.Admin), "bad-id"));

        Assert.Equal(404, exception.StatusCode);
    }

    [Fact]
    public async Task DeleteAsync_ThrowsNotFound_WhenPatientDoesNotExist()
    {
        _repository
            .Setup(repository => repository.DeleteAsync(OtherPatientId))
            .ReturnsAsync(false);

        var service = CreateService();

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => service.DeleteAsync(StaffUser(Roles.Admin), OtherPatientId));

        Assert.Equal(404, exception.StatusCode);
    }
}
