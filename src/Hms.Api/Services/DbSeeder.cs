using Hms.Api.Models;
using MongoDB.Driver;

namespace Hms.Api.Services;

public class DbSeeder
{
    private sealed record DemoUser(
        string Role,
        string FullName,
        string Email,
        string Phone,
        string Password);

    private static readonly DemoUser[] DemoUsers =
    {
        new(Roles.Admin, "Rajesh Mehta", "admin@hms.com", "9876543210", "Admin@123"),
        new(Roles.Patient, "Rohan Desai", "patient@hms.com", "9876543213", "Patient@123")
    };

    private readonly UserService _userService;
    private readonly IMongoDatabase _database;
    private readonly ILogger<DbSeeder> _logger;

    public DbSeeder(
        UserService userService,
        IMongoDatabase database,
        ILogger<DbSeeder> logger)
    {
        _userService = userService;
        _database = database;
        _logger = logger;
    }

    public async Task SeedAsync()
    {
        foreach (var demo in DemoUsers)
        {
            var user = await _userService.FindByEmailAsync(demo.Email);

            if (user is null)
            {
                user = await _userService.CreateAsync(
                    demo.Email,
                    demo.Password,
                    demo.FullName,
                    demo.Role,
                    isActive: true,
                    phone: demo.Phone);

                _logger.LogInformation(
                    "Seeded demo {Role} account {Email}.",
                    demo.Role,
                    demo.Email);
            }

            if (demo.Role == Roles.Patient)
            {
                await EnsurePatientProfileAsync(user);
            }
        }
    }

    private async Task EnsurePatientProfileAsync(User user)
    {
        var patients = _database.GetCollection<Patient>(CollectionNames.Patients);

        if (await patients.Find(patient => patient.UserId == user.Id).AnyAsync())
        {
            return;
        }

        var uhid = PatientService.GenerateUhid();
        while (await patients.Find(patient => patient.UHID == uhid).AnyAsync())
        {
            uhid = PatientService.GenerateUhid();
        }

        await patients.InsertOneAsync(new Patient
        {
            UserId = user.Id,
            UHID = uhid,
            FullName = user.FullName,
            DateOfBirth = new DateTime(1995, 6, 15, 0, 0, 0, DateTimeKind.Utc),
            Gender = "Male",
            Phone = user.Phone,
            Address = "Ahmedabad, Gujarat",
            BloodGroup = "O+",
            Allergies = "None known",
            RegisteredOn = DateTime.UtcNow
        });
    }
}
