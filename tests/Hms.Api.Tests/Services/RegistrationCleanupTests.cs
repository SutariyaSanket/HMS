using System.Net;
using System.Reflection;
using Hms.Api.Dtos;
using Hms.Api.Middleware;
using Hms.Api.Models;
using Hms.Api.Services;
using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.Core.Clusters;
using MongoDB.Driver.Core.Connections;
using MongoDB.Driver.Core.Servers;
using Moq;

namespace Hms.Api.Tests.Services;

public class RegistrationCleanupTests
{
    [Fact]
    public async Task UserService_CreateAsync_ThrowsConflict_WhenMongoReportsDuplicateKey()
    {
        var repository = new Mock<IUserRepository>();
        repository
            .Setup(repo => repo.FindByEmailAsync("race@example.com"))
            .ReturnsAsync((User?)null);
        repository
            .Setup(repo => repo.InsertAsync(It.IsAny<User>()))
            .ThrowsAsync(CreateDuplicateKeyException());
        var service = new UserService(repository.Object, new PasswordHasher());

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => service.CreateAsync("race@example.com", "Secret123!", "Rahul Desai", Roles.Patient));

        Assert.Equal(409, exception.StatusCode);
        Assert.Equal("CONFLICT", exception.Code);
        Assert.Equal("A user with this email already exists.", exception.Message);
    }

    [Fact]
    public async Task AuthService_RegisterAsync_DeletesCreatedUser_WhenPatientInsertFails()
    {
        User? insertedUser = null;
        var userRepository = new Mock<IUserRepository>();
        userRepository
            .Setup(repo => repo.InsertAsync(It.IsAny<User>()))
            .Callback<User>(user =>
            {
                user.Id = "created-user-id";
                insertedUser = user;
            })
            .Returns(Task.CompletedTask);
        userRepository
            .Setup(repo => repo.DeleteAsync("created-user-id"))
            .ReturnsAsync(true);

        var patientRepository = new Mock<IPatientRepository>();
        patientRepository
            .Setup(repo => repo.InsertAsync(It.IsAny<Patient>()))
            .ThrowsAsync(new InvalidOperationException("patient insert failed"));

        var userService = new UserService(userRepository.Object, new PasswordHasher());
        var authService = new AuthService(userService, patientRepository.Object, new FakeTokenService());

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => authService.RegisterAsync(new RegisterRequest
            {
                Email = "new@example.com",
                Password = "Secret123!",
                FullName = "Ananya Patel",
                DateOfBirth = new DateTime(2000, 5, 1),
                Gender = "Female",
                Phone = "9876543210"
            }));

        Assert.NotNull(insertedUser);
        userRepository.Verify(repo => repo.DeleteAsync("created-user-id"), Times.Once);
    }

    private static MongoDuplicateKeyException CreateDuplicateKeyException()
    {
        var connectionId = new ConnectionId(
            new ServerId(new ClusterId(), new DnsEndPoint("localhost", 27017)));
        var constructor = typeof(MongoDuplicateKeyException).GetConstructor(
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
            binder: null,
            new[] { typeof(ConnectionId), typeof(string), typeof(WriteConcernResult) },
            modifiers: null)!;

        return (MongoDuplicateKeyException)constructor.Invoke(
            new object[] { connectionId, "insert failed", new WriteConcernResult(new BsonDocument()) });
    }

    private sealed class FakeTokenService : IJwtTokenService
    {
        public string CreateToken(User user) => "test-token";
    }
}
