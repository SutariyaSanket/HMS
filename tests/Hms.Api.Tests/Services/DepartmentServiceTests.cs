using Hms.Api.Dtos;
using Hms.Api.Middleware;
using Hms.Api.Models;
using Hms.Api.Services;
using Moq;

namespace Hms.Api.Tests.Services;

public class DepartmentServiceTests
{
    private const string DepartmentId = "64b7f9c2a1b2c3d4e5f60200";

    private readonly Mock<IDepartmentRepository> _departments = new();
    private readonly Mock<IDoctorRepository> _doctors = new();

    private DepartmentService CreateService() =>
        new(_departments.Object, _doctors.Object);

    [Fact]
    public async Task CreateAsync_ThrowsConflict_WhenNameAlreadyExists()
    {
        _departments
            .Setup(repository => repository.FindByNameAsync("Cardiology"))
            .ReturnsAsync(new Department { Id = DepartmentId, Name = "Cardiology" });

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().CreateAsync(new CreateDepartmentRequest { Name = "Cardiology" }));

        Assert.Equal(409, exception.StatusCode);
        Assert.Equal("CONFLICT", exception.Code);
        _departments.Verify(repository => repository.InsertAsync(It.IsAny<Department>()), Times.Never);
    }

    [Fact]
    public async Task CreateAsync_TrimsNameAndInserts()
    {
        _departments
            .Setup(repository => repository.FindByNameAsync("Cardiology"))
            .ReturnsAsync((Department?)null);

        var result = await CreateService().CreateAsync(
            new CreateDepartmentRequest { Name = "  Cardiology  ", Description = " Heart " });

        Assert.Equal("Cardiology", result.Name);
        Assert.Equal("Heart", result.Description);
        _departments.Verify(
            repository => repository.InsertAsync(It.Is<Department>(department =>
                department.Name == "Cardiology" && department.Description == "Heart")),
            Times.Once);
    }

    [Fact]
    public async Task UpdateAsync_ThrowsConflict_WhenNameBelongsToAnotherDepartment()
    {
        var department = new Department { Id = DepartmentId, Name = "Cardiology" };
        var other = new Department { Id = "64b7f9c2a1b2c3d4e5f60299", Name = "Neurology" };

        _departments.Setup(repository => repository.FindByIdAsync(DepartmentId)).ReturnsAsync(department);
        _departments.Setup(repository => repository.FindByNameAsync("Neurology")).ReturnsAsync(other);

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().UpdateAsync(
                DepartmentId,
                new UpdateDepartmentRequest { Name = "Neurology" }));

        Assert.Equal(409, exception.StatusCode);
        _departments.Verify(repository => repository.UpdateAsync(It.IsAny<Department>()), Times.Never);
    }

    [Fact]
    public async Task DeleteAsync_ThrowsConflict_WhenDoctorsReferenceDepartment()
    {
        var department = new Department { Id = DepartmentId, Name = "Cardiology" };

        _departments.Setup(repository => repository.FindByIdAsync(DepartmentId)).ReturnsAsync(department);
        _doctors.Setup(repository => repository.CountByDepartmentAsync(DepartmentId)).ReturnsAsync(2);

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().DeleteAsync(DepartmentId));

        Assert.Equal(409, exception.StatusCode);
        Assert.Equal("CONFLICT", exception.Code);
        _departments.Verify(repository => repository.DeleteAsync(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task DeleteAsync_Deletes_WhenNoDoctorsReferenceDepartment()
    {
        var department = new Department { Id = DepartmentId, Name = "Cardiology" };

        _departments.Setup(repository => repository.FindByIdAsync(DepartmentId)).ReturnsAsync(department);
        _doctors.Setup(repository => repository.CountByDepartmentAsync(DepartmentId)).ReturnsAsync(0);
        _departments.Setup(repository => repository.DeleteAsync(DepartmentId)).ReturnsAsync(true);

        await CreateService().DeleteAsync(DepartmentId);

        _departments.Verify(repository => repository.DeleteAsync(DepartmentId), Times.Once);
    }

    [Fact]
    public async Task DeleteAsync_ThrowsNotFound_ForInvalidId()
    {
        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().DeleteAsync("not-an-object-id"));

        Assert.Equal(404, exception.StatusCode);
        _doctors.Verify(
            repository => repository.CountByDepartmentAsync(It.IsAny<string>()),
            Times.Never);
    }

    [Fact]
    public async Task ListAsync_ClampsPaging()
    {
        _departments
            .Setup(repository => repository.ListAsync(It.IsAny<string?>(), It.IsAny<int>(), It.IsAny<int>()))
            .ReturnsAsync(new List<Department>());

        var result = await CreateService().ListAsync(0, 500, "card");

        Assert.Equal(1, result.Page);
        Assert.Equal(50, result.PageSize);
        _departments.Verify(repository => repository.ListAsync("card", 0, 50), Times.Once);
    }
}
