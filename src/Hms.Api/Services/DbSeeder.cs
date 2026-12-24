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
        new(Roles.Doctor, "Dr. Priya Sharma", "doctor@hms.com", "9876543211", "Doctor@123"),
        new(Roles.Receptionist, "Anjali Patel", "reception@hms.com", "9876543212", "Reception@123"),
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

            if (demo.Role == Roles.Doctor)
            {
                await EnsureDoctorProfileAsync(user);
            }
            else if (demo.Role == Roles.Patient)
            {
                await EnsurePatientProfileAsync(user);
            }
        }
    }

    private async Task EnsureDoctorProfileAsync(User user)
    {
        var doctors = _database.GetCollection<Doctor>(CollectionNames.Doctors);

        if (await doctors.Find(doctor => doctor.UserId == user.Id).AnyAsync())
        {
            return;
        }

        var department = await GetOrCreateDepartmentAsync();
        var suffix = user.Id.Length >= 6 ? user.Id[^6..].ToUpperInvariant() : user.Id.ToUpperInvariant();

        await doctors.InsertOneAsync(new Doctor
        {
            UserId = user.Id,
            RegistrationNo = $"GMC-DEMO-{suffix}",
            FullName = user.FullName,
            Gender = "Female",
            DepartmentId = department.Id,
            DepartmentCode = department.Code,
            ExperienceYears = 12,
            Phone = user.Phone,
            Email = user.Email,
            Room = "G-01",
            IsActive = true,
            Specialization = "General Medicine",
            Qualification = "MBBS, MD (Medicine)",
            ConsultationFee = department.ConsultationFee > 0 ? department.ConsultationFee : 300m,
            SlotMinutes = 30,
            Availability = Enumerable.Range(1, 5)
                .Select(day => new AvailabilitySlot
                {
                    DayOfWeek = day,
                    StartTime = "09:00",
                    EndTime = "17:00"
                })
                .ToList()
        });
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

    private async Task<Department> GetOrCreateDepartmentAsync()
    {
        var departments = _database.GetCollection<Department>(CollectionNames.Departments);

        var department = await departments.Find(item => item.Code == "GEN").FirstOrDefaultAsync()
            ?? await departments.Find(Builders<Department>.Filter.Empty).FirstOrDefaultAsync();

        if (department is not null)
        {
            return department;
        }

        department = new Department
        {
            Code = "GEN",
            Name = "General Medicine (OPD)",
            Description = "General Medicine (OPD)",
            Floor = "Ground",
            Rooms = "G1-G6",
            Type = "OPD",
            ConsultationFee = 300m,
            IsActive = true
        };

        await departments.InsertOneAsync(department);
        return department;
    }
}
