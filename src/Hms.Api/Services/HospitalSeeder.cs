using System.Security.Cryptography;
using System.Text;
using Hms.Api.Models;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Hms.Api.Services;

/// <summary>
/// Deterministic, idempotent seed for Sanjeevani Hospital.
/// Static documents use deterministic ObjectIds derived from stable keys, so a
/// second startup never creates duplicates. Appointment dates are anchored to the
/// first-run clinic date stored in seedState.
/// </summary>
public class HospitalSeeder
{
    public const string SeedKey = "hospital-seed-v1";
    private const string DefaultTimeZone = "Asia/Kolkata";

    private readonly IMongoDatabase _database;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IConfiguration _configuration;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<HospitalSeeder> _logger;

    public HospitalSeeder(
        IMongoDatabase database,
        IPasswordHasher passwordHasher,
        IConfiguration configuration,
        TimeProvider timeProvider,
        ILogger<HospitalSeeder> logger)
    {
        _database = database;
        _passwordHasher = passwordHasher;
        _configuration = configuration;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task SeedAsync()
    {
        await MigrateLegacyBrandingAsync();

        var seedState = _database.GetCollection<SeedState>(CollectionNames.SeedState);
        var existingState = await seedState
            .Find(state => state.Key == SeedKey)
            .FirstOrDefaultAsync();

        if (existingState is not null)
        {
            _logger.LogInformation("Hospital seed already present; skipping.");
            return;
        }

        var seedPassword = _configuration["Seed:Password"];

        if (string.IsNullOrWhiteSpace(seedPassword)
            || seedPassword.StartsWith("REPLACE", StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogWarning("Seed:Password is not configured. Skipping hospital demo seed.");
            return;
        }

        var timeZone = ResolveTimeZone(_configuration["Clinic:TimeZone"]);
        var utcNow = _timeProvider.GetUtcNow().UtcDateTime;
        var anchorDate = DateOnly.FromDateTime(
            TimeZoneInfo.ConvertTimeFromUtc(utcNow, timeZone));

        var departments = await SeedDepartmentsAsync();
        var users = await SeedStaffUsersAsync(seedPassword);
        var doctors = await SeedDoctorsAsync(
            departments,
            users,
            seedPassword,
            timeZone);
        await SeedSchedulesAsync(doctors);
        await SeedHolidaysAsync(anchorDate);
        var patients = await SeedPatientsAsync(anchorDate, timeZone);
        await SeedAppointmentsAsync(
            anchorDate,
            timeZone,
            departments,
            doctors,
            patients,
            utcNow);

        await seedState.InsertOneAsync(new SeedState
        {
            Id = DeterministicId("seed-state:" + SeedKey),
            Key = SeedKey,
            Version = 1,
            CreatedAt = utcNow,
            UpdatedAt = utcNow
        });

        _logger.LogInformation(
            "Hospital demo seed completed for anchor date {AnchorDate}.",
            anchorDate);
    }

    // ---------------------------------------------------------------------
    // Departments
    // ---------------------------------------------------------------------
    private static readonly (string Code, string Name, string Floor, string Rooms, string Type, decimal Fee)[] DepartmentSeed =
    {
        ("EMR", "Emergency & Casualty", "Ground", "E1–E6", "24x7", 500m),
        ("GEN", "General Medicine (OPD)", "Ground", "G1–G6", "OPD", 300m),
        ("PED", "Paediatrics", "Ground", "G7–G9", "OPD", 400m),
        ("CAR", "Cardiology", "1", "101–104", "OPD", 800m),
        ("ORT", "Orthopaedics", "1", "105–108", "OPD", 600m),
        ("OBG", "Obstetrics & Gynaecology", "1", "109–112", "OPD", 600m),
        ("SUR", "General Surgery", "1", "113–115", "OPD", 500m),
        ("NEU", "Neurology", "2", "201–203", "OPD", 800m),
        ("GAS", "Gastroenterology", "2", "204–205", "OPD", 700m),
        ("PUL", "Pulmonology", "2", "206–207", "OPD", 600m),
        ("NEP", "Nephrology", "2", "208–209", "OPD", 700m),
        ("URO", "Urology", "2", "210–211", "OPD", 700m),
        ("ENT", "ENT", "3", "301–302", "OPD", 500m),
        ("OPH", "Ophthalmology", "3", "303–304", "OPD", 500m),
        ("DER", "Dermatology", "3", "305–306", "OPD", 500m),
        ("PSY", "Psychiatry", "3", "307–308", "OPD", 700m),
        ("DEN", "Dental", "3", "309–310", "OPD", 300m),
        ("ONC", "Oncology", "4", "401–403", "OPD", 900m),
        ("PHY", "Physiotherapy", "Ground", "P1–P3", "OPD", 400m),
        ("RAD", "Radiology (X-Ray, USG, CT, MRI)", "Basement", "B1–B5", "Support", 0m),
        ("LAB", "Pathology / Laboratory", "Basement", "L1–L3", "Support", 0m),
        ("PHM", "Pharmacy", "Ground", "—", "Support, 24x7", 0m),
        ("ICU", "ICU / Critical Care", "4", "ICU1–ICU12", "In-patient", 0m),
        ("WRD", "General Wards (Male / Female / Private)", "5", "W1–W30", "In-patient", 0m)
    };

    private async Task<Dictionary<string, Department>> SeedDepartmentsAsync()
    {
        var collection = _database.GetCollection<Department>(CollectionNames.Departments);
        var result = new Dictionary<string, Department>(StringComparer.Ordinal);

        foreach (var item in DepartmentSeed)
        {
            var id = DeterministicId("department:" + item.Code);
            var existing = await collection.Find(d => d.Id == id).FirstOrDefaultAsync();

            if (existing is null)
            {
                existing = new Department
                {
                    Id = id,
                    Code = item.Code,
                    Name = item.Name,
                    Description = item.Name,
                    Floor = item.Floor,
                    Rooms = item.Rooms,
                    Type = item.Type,
                    ConsultationFee = item.Fee,
                    IsActive = true
                };
                await collection.InsertOneAsync(existing);
            }

            result[item.Code] = existing;
        }

        return result;
    }

    // ---------------------------------------------------------------------
    // Doctors and staff
    // ---------------------------------------------------------------------
    private sealed record DoctorSeedRow(
        string Name,
        string Dept,
        string Qualification,
        int Exp,
        string Gender,
        int WeeklyOff,
        string? ShiftStart = null,
        string? ShiftEnd = null);

    private static readonly DoctorSeedRow[] DoctorSeed =
    {
        new("Dr. Rajesh Patel", "GEN", "MBBS, MD (Medicine)", 18, "Male", 1),
        new("Dr. Meena Iyer", "GEN", "MBBS, MD (Medicine)", 11, "Female", 3),
        new("Dr. Sunil Deshmukh", "GEN", "MBBS, DNB (Medicine)", 7, "Male", 5),
        new("Dr. Anita Shah", "PED", "MBBS, MD (Paediatrics)", 14, "Female", 2),
        new("Dr. Kiran Joshi", "PED", "MBBS, DCH", 9, "Male", 4),
        new("Dr. Vikram Mehta", "CAR", "MBBS, MD, DM (Cardiology)", 21, "Male", 3),
        new("Dr. Priya Nair", "CAR", "MBBS, MD, DM (Cardiology)", 12, "Female", 5),
        new("Dr. Harsh Trivedi", "ORT", "MBBS, MS (Orthopaedics)", 16, "Male", 1),
        new("Dr. Farhan Qureshi", "ORT", "MBBS, MS (Orthopaedics)", 8, "Male", 4),
        new("Dr. Neha Kulkarni", "OBG", "MBBS, MS (OBG)", 15, "Female", 2),
        new("Dr. Sapna Reddy", "OBG", "MBBS, DGO, DNB", 10, "Female", 4),
        new("Dr. Amit Chaudhary", "SUR", "MBBS, MS (Surgery)", 17, "Male", 3),
        new("Dr. Rohan Bhatt", "SUR", "MBBS, MS (Surgery)", 6, "Male", 6),
        new("Dr. Lakshmi Venkatesh", "NEU", "MBBS, MD, DM (Neurology)", 19, "Female", 0),
        new("Dr. Pranav Desai", "GAS", "MBBS, MD, DM (Gastro)", 13, "Male", 0),
        new("Dr. Zoya Khan", "PUL", "MBBS, MD (Pulmonary Med.)", 9, "Female", 0),
        new("Dr. Manoj Agarwal", "NEP", "MBBS, MD, DM (Nephrology)", 14, "Male", 0),
        new("Dr. Suresh Pillai", "URO", "MBBS, MS, MCh (Urology)", 20, "Male", 0),
        new("Dr. Tanvi Parekh", "ENT", "MBBS, MS (ENT)", 8, "Female", 1),
        new("Dr. Arjun Menon", "ENT", "MBBS, DNB (ENT)", 12, "Male", 4),
        new("Dr. Ishita Banerjee", "OPH", "MBBS, MS (Ophthalmology)", 11, "Female", 2),
        new("Dr. Ramesh Gupta", "OPH", "MBBS, MS (Ophthalmology)", 22, "Male", 5),
        new("Dr. Kavita Singh", "DER", "MBBS, MD (Dermatology)", 10, "Female", 0),
        new("Dr. Aditya Rao", "PSY", "MBBS, MD (Psychiatry)", 13, "Male", 0),
        new("Dr. Nisha Thakkar", "DEN", "BDS, MDS", 7, "Female", 0),
        new("Dr. Sandeep Kapoor", "ONC", "MBBS, MD, DM (Oncology)", 18, "Male", 0),
        new("Dr. Pooja Sharma", "PHY", "BPT, MPT", 6, "Female", 0),
        new("Dr. Imran Sheikh", "EMR", "MBBS, MD (Emergency Med.)", 10, "Male", 2, "08:00", "16:00"),
        new("Dr. Deepa Krishnan", "EMR", "MBBS, MD (Emergency Med.)", 8, "Female", 3, "16:00", "24:00"),
        new("Dr. Yash Solanki", "RAD", "MBBS, MD (Radiology)", 12, "Male", 0)
    };

    private static readonly (string Name, string Role, string LocalPart)[] StaffSeed =
    {
        ("Bhavna Modi", Roles.Receptionist, "bhavna.modi"),
        ("Salim Ansari", Roles.Receptionist, "salim.ansari"),
        ("Geeta Yadav", Roles.Nurse, "geeta.yadav"),
        ("Rekha Solanki", Roles.Nurse, "rekha.solanki"),
        ("Mahesh Chavda", Roles.Nurse, "mahesh.chavda"),
        ("Sunita Parmar", Roles.Nurse, "sunita.parmar"),
        ("Dinesh Vaghela", Roles.Pharmacist, "dinesh.vaghela"),
        ("Hetal Panchal", Roles.LabTechnician, "hetal.panchal")
    };

    private async Task<Dictionary<string, User>> SeedStaffUsersAsync(string seedPassword)
    {
        var collection = _database.GetCollection<User>(CollectionNames.Users);
        var result = new Dictionary<string, User>(StringComparer.Ordinal);
        var phoneRandom = new DeterministicRandom(20260101);
        var staffIndex = 0;

        foreach (var staff in StaffSeed)
        {
            var email = $"{staff.LocalPart}@sanjeevani.example";
            var id = DeterministicId("user:staff:" + email);
            var existing = await collection.Find(u => u.Id == id).FirstOrDefaultAsync();

            if (existing is null)
            {
                existing = new User
                {
                    Id = id,
                    Email = email,
                    PasswordHash = _passwordHasher.Hash(seedPassword),
                    FullName = staff.Name,
                    Role = staff.Role,
                    IsActive = true
                };
                await collection.InsertOneAsync(existing);
            }

            result[staff.Role + ":" + staff.LocalPart] = existing;
            staffIndex++;
        }

        // Admin user is seeded by AdminSeeder using Admin:Email / Admin:Password.
        // Ensure one exists even if AdminSeeder config was not supplied.
        var adminEmail = _configuration["Admin:Email"];
        var adminPassword = _configuration["Admin:Password"];
        if (!string.IsNullOrWhiteSpace(adminEmail)
            && !string.IsNullOrWhiteSpace(adminPassword)
            && await collection.Find(u => u.Email == adminEmail).FirstOrDefaultAsync() is User admin)
        {
            result["Admin:admin"] = admin;
        }

        _ = phoneRandom;
        _ = staffIndex;
        return result;
    }

    private async Task<Dictionary<string, Doctor>> SeedDoctorsAsync(
        Dictionary<string, Department> departments,
        Dictionary<string, User> staffUsers,
        string seedPassword,
        TimeZoneInfo timeZone)
    {
        var users = _database.GetCollection<User>(CollectionNames.Users);
        var doctors = _database.GetCollection<Doctor>(CollectionNames.Doctors);
        var result = new Dictionary<string, Doctor>(StringComparer.Ordinal);
        var phoneRandom = new DeterministicRandom(20260102);
        var yearRandom = new DeterministicRandom(20260103);
        var doctorIndex = 0;

        foreach (var row in DoctorSeed)
        {
            var fullName = row.Name;
            var plainName = fullName.StartsWith("Dr. ", StringComparison.Ordinal)
                ? fullName[4..]
                : fullName;
            var email = ToEmail(plainName);
            var userId = DeterministicId("user:doctor:" + email);
            var doctorId = DeterministicId("doctor:" + email);

            var user = await users.Find(u => u.Id == userId).FirstOrDefaultAsync();
            if (user is null)
            {
                user = new User
                {
                    Id = userId,
                    Email = email,
                    PasswordHash = _passwordHasher.Hash(seedPassword),
                    FullName = fullName,
                    Role = Roles.Doctor,
                    IsActive = true
                };
                await users.InsertOneAsync(user);
            }

            var department = departments[row.Dept];
            var existing = await doctors.Find(d => d.Id == doctorId).FirstOrDefaultAsync();

            if (existing is null)
            {
                var regYear = 1990 + yearRandom.Next(30);
                var registrationNo = $"GMC-{regYear}-{4521 + doctorIndex:D5}";
                var slotMinutes = SlotMinutesFor(row.Dept);
                existing = new Doctor
                {
                    Id = doctorId,
                    UserId = userId,
                    RegistrationNo = registrationNo,
                    FullName = fullName,
                    Gender = row.Gender,
                    DepartmentId = department.Id,
                    DepartmentCode = row.Dept,
                    ExperienceYears = row.Exp,
                    Phone = GeneratePhone(phoneRandom, "91"),
                    Email = email,
                    Room = RoomFor(department, doctorIndex),
                    IsActive = true,
                    Specialization = SpecializationFor(row.Dept),
                    Qualification = row.Qualification,
                    ConsultationFee = department.ConsultationFee,
                    SlotMinutes = slotMinutes
                };
                await doctors.InsertOneAsync(existing);
            }

            result[row.Name] = existing;
            doctorIndex++;
        }

        // Department heads: most experienced doctor in each department.
        var deptCollection = _database.GetCollection<Department>(CollectionNames.Departments);
        foreach (var group in DoctorSeed.GroupBy(row => row.Dept))
        {
            var headRow = group.OrderByDescending(row => row.Exp).First();
            var head = result[headRow.Name];
            var department = departments[group.Key];

            if (string.IsNullOrWhiteSpace(department.HeadDoctorId))
            {
                department.HeadDoctorId = head.Id;
                await deptCollection.ReplaceOneAsync(
                    d => d.Id == department.Id,
                    department);
            }
        }

        _ = staffUsers;
        _ = timeZone;
        return result;
    }

    private static string SpecializationFor(string deptCode) => deptCode switch
    {
        "GEN" => "General Medicine",
        "PED" => "Paediatrics",
        "CAR" => "Cardiology",
        "ORT" => "Orthopaedics",
        "OBG" => "Obstetrics & Gynaecology",
        "SUR" => "General Surgery",
        "NEU" => "Neurology",
        "GAS" => "Gastroenterology",
        "PUL" => "Pulmonology",
        "NEP" => "Nephrology",
        "URO" => "Urology",
        "ENT" => "ENT",
        "OPH" => "Ophthalmology",
        "DER" => "Dermatology",
        "PSY" => "Psychiatry",
        "DEN" => "Dentistry",
        "ONC" => "Oncology",
        "PHY" => "Physiotherapy",
        "EMR" => "Emergency Medicine",
        "RAD" => "Radiology",
        _ => deptCode
    };

    private static int SlotMinutesFor(string deptCode) => deptCode switch
    {
        "GEN" or "PED" or "ENT" or "DEN" or "DER" => 15,
        "NEU" or "ONC" => 30,
        _ => 20
    };

    private static string RoomFor(Department department, int index)
    {
        var rooms = department.Rooms.Split('–', '-');
        if (rooms.Length > 0 && !string.IsNullOrWhiteSpace(rooms[0]) && rooms[0] != "—")
        {
            var pick = rooms[Math.Min(index, rooms.Length - 1)].Trim();
            return pick;
        }

        return $"Room {index + 1}";
    }

    // ---------------------------------------------------------------------
    // Schedules and holidays
    // ---------------------------------------------------------------------
    private async Task SeedSchedulesAsync(Dictionary<string, Doctor> doctors)
    {
        var schedules = _database.GetCollection<DoctorSchedule>(CollectionNames.DoctorSchedules);
        var doctorCollection = _database.GetCollection<Doctor>(CollectionNames.Doctors);
        var rowByName = DoctorSeed.ToDictionary(row => row.Name, StringComparer.Ordinal);

        foreach (var pair in doctors)
        {
            var doctor = pair.Value;
            var row = rowByName[pair.Key];
            var slotMinutes = SlotMinutesFor(row.Dept);
            var isEmergency = row.Dept == "EMR";
            var availability = new List<AvailabilitySlot>();

            for (var day = 0; day <= 6; day++)
            {
                // Emergency runs every day including Sunday; OPD doctors take Sunday
                // and their staggered weekly off day.
                var isOff = !isEmergency && (day == 0 || day == row.WeeklyOff);
                var sessions = new List<ScheduleSession>();

                if (!isOff)
                {
                    if (isEmergency && row.ShiftStart is not null && row.ShiftEnd is not null)
                    {
                        sessions.Add(new ScheduleSession
                        {
                            Start = row.ShiftStart,
                            End = row.ShiftEnd,
                            SlotMinutes = slotMinutes,
                            MaxPatients = 0
                        });
                    }
                    else
                    {
                        sessions.Add(new ScheduleSession
                        {
                            Start = "09:00",
                            End = "13:00",
                            SlotMinutes = slotMinutes,
                            MaxPatients = SessionCapacity("09:00", "13:00", slotMinutes)
                        });

                        if (row.Dept is "GEN" or "PED")
                        {
                            sessions.Add(new ScheduleSession
                            {
                                Start = "16:00",
                                End = "20:00",
                                SlotMinutes = slotMinutes,
                                MaxPatients = SessionCapacity("16:00", "20:00", slotMinutes)
                            });
                        }
                        else if (row.Dept != "RAD")
                        {
                            sessions.Add(new ScheduleSession
                            {
                                Start = "16:00",
                                End = "19:00",
                                SlotMinutes = slotMinutes,
                                MaxPatients = SessionCapacity("16:00", "19:00", slotMinutes)
                            });
                        }
                    }
                }

                var scheduleId = DeterministicId($"schedule:{doctor.Id}:{day}");
                var exists = await schedules.Find(s => s.Id == scheduleId).FirstOrDefaultAsync();

                if (exists is null)
                {
                    await schedules.InsertOneAsync(new DoctorSchedule
                    {
                        Id = scheduleId,
                        DoctorId = doctor.Id,
                        DayOfWeek = day,
                        Sessions = sessions,
                        IsOff = isOff
                    });
                }

                if (isEmergency)
                {
                    // Emergency is walk-in only; no bookable OPD slots are exposed.
                    continue;
                }

                foreach (var session in sessions)
                {
                    availability.Add(new AvailabilitySlot
                    {
                        DayOfWeek = day,
                        StartTime = session.Start,
                        EndTime = session.End
                    });
                }
            }

            if (doctor.Availability.Count == 0 && availability.Count > 0)
            {
                doctor.Availability = availability;
                doctor.SlotMinutes = slotMinutes;
                await doctorCollection.ReplaceOneAsync(d => d.Id == doctor.Id, doctor);
            }
            else if (doctor.SlotMinutes == 0)
            {
                doctor.SlotMinutes = slotMinutes;
                await doctorCollection.ReplaceOneAsync(d => d.Id == doctor.Id, doctor);
            }
        }
    }

    private static int SessionCapacity(string start, string end, int slotMinutes)
    {
        var startTs = TimeSpan.Parse(start);
        var endTs = TimeSpan.Parse(end);
        return (int)((endTs - startTs).TotalMinutes / slotMinutes);
    }

    private async Task SeedHolidaysAsync(DateOnly anchorDate)
    {
        var collection = _database.GetCollection<Holiday>(CollectionNames.Holidays);
        var seeds = new (int Month, int Day, string Name)[]
        {
            (1, 26, "Republic Day"),
            (8, 15, "Independence Day"),
            (10, 2, "Gandhi Jayanti"),
            (12, 25, "Christmas")
        };

        foreach (var seed in seeds)
        {
            var id = DeterministicId($"holiday:{seed.Month:D2}-{seed.Day:D2}");
            if (await collection.Find(h => h.Id == id).AnyAsync())
            {
                continue;
            }

            await collection.InsertOneAsync(new Holiday
            {
                Id = id,
                Date = new DateTime(anchorDate.Year, seed.Month, seed.Day, 0, 0, 0, DateTimeKind.Utc),
                Name = seed.Name,
                AppliesTo = "All",
                RecurringAnnual = true,
                CreatedAt = new DateTime(anchorDate.Year, seed.Month, seed.Day, 0, 0, 0, DateTimeKind.Utc),
                UpdatedAt = new DateTime(anchorDate.Year, seed.Month, seed.Day, 0, 0, 0, DateTimeKind.Utc)
            });
        }
    }

    // ---------------------------------------------------------------------
    // Patients
    // ---------------------------------------------------------------------
    private static readonly string[] MaleFirstNames =
    {
        "Aarav", "Vivaan", "Aditya", "Krishna", "Rahul", "Ravi", "Sanjay", "Mukesh",
        "Dilip", "Bharat", "Naresh", "Jayesh", "Kalpesh", "Hiren", "Nitin", "Prakash",
        "Gopal", "Imtiyaz", "Harpreet", "Sandeep"
    };

    private static readonly string[] FemaleFirstNames =
    {
        "Aanya", "Diya", "Ishani", "Kavya", "Riya", "Sneha", "Pooja", "Sunita",
        "Lata", "Jyoti", "Hetal", "Nirali", "Bhavna", "Meera", "Shreya", "Fatima",
        "Gurpreet", "Rekha", "Anjali", "Divya"
    };

    private static readonly string[] Surnames =
    {
        "Patel", "Shah", "Mehta", "Desai", "Joshi", "Trivedi", "Parmar", "Solanki",
        "Chauhan", "Rathod", "Sharma", "Verma", "Gupta", "Yadav", "Singh", "Reddy",
        "Nair", "Iyer", "Kulkarni", "Pawar", "Khan", "Ansari", "Qureshi", "Kaur",
        "Banerjee"
    };

    private static readonly (string City, string State, string Pincode)[] AddressSeeds =
    {
        ("Ahmedabad", "Gujarat", "380015"),
        ("Ahmedabad", "Gujarat", "380061"),
        ("Gandhinagar", "Gujarat", "382421"),
        ("Surat", "Gujarat", "395007"),
        ("Vadodara", "Gujarat", "390007"),
        ("Rajkot", "Gujarat", "360005"),
        ("Mumbai", "Maharashtra", "400053"),
        ("Pune", "Maharashtra", "411004"),
        ("Delhi", "Delhi", "110016"),
        ("Jaipur", "Rajasthan", "302017")
    };

    private static readonly string[] Areas =
    {
        "Satellite", "Vastrapur", "Bopal", "Maninagar", "Navrangpura", "Chandkheda",
        "Karelibaug", "Alkapuri", "Kalavad Road", "Andheri West", "Kothrud",
        "Hauz Khas", "Malviya Nagar"
    };

    private static readonly string[] BloodGroups = { "A+", "A-", "B+", "B-", "AB+", "AB-", "O+", "O-" };
    private static readonly string[] Allergies = { "None known", "None known", "None known", "Penicillin", "Sulfa drugs", "Dust" };

    private async Task<List<Patient>> SeedPatientsAsync(DateOnly anchorDate, TimeZoneInfo timeZone)
    {
        var collection = _database.GetCollection<Patient>(CollectionNames.Patients);
        var random = new DeterministicRandom(20260101);
        var patients = new List<Patient>();
        var usedNames = new HashSet<string>(StringComparer.Ordinal);
        var usedPhones = new HashSet<string>(StringComparer.Ordinal);

        var attempt = 0;
        while (patients.Count < 60 && attempt < 5000)
        {
            attempt++;
            var gender = random.Next(2) == 0 ? "Male" : "Female";
            var first = gender == "Male"
                ? MaleFirstNames[random.Next(MaleFirstNames.Length)]
                : FemaleFirstNames[random.Next(FemaleFirstNames.Length)];
            var last = Surnames[random.Next(Surnames.Length)];
            var fullName = $"{first} {last}";

            var bucket = random.Next(100);
            int age;
            if (bucket < 15)
            {
                age = 1 + random.Next(12);
            }
            else if (bucket < 70)
            {
                age = 13 + random.Next(42);
            }
            else
            {
                age = 55 + random.Next(36);
            }

            var dob = anchorDate.AddYears(-age).AddDays(-random.Next(365));
            var uniqueKey = $"{fullName}|{dob:yyyy-MM-dd}";
            if (!usedNames.Add(uniqueKey))
            {
                continue;
            }

            string phone;
            do
            {
                phone = GeneratePhone(random, "98");
            }
            while (!usedPhones.Add(phone));

            var bloodIndex = random.Next(100);
            var blood = bloodIndex < 32 ? "B+" : bloodIndex < 64 ? "O+" : BloodGroups[random.Next(BloodGroups.Length)];
            var addressSeed = AddressSeeds[random.Next(AddressSeeds.Length)];
            var address = $"House {1 + random.Next(250)}, {Areas[random.Next(Areas.Length)]}, {addressSeed.City}, {addressSeed.State} - {addressSeed.Pincode}";
            var allergy = Allergies[random.Next(Allergies.Length)];

            var emergencyName = age < 18
                ? $"{(random.Next(2) == 0 ? "Mr." : "Mrs.")} {MaleFirstNames[random.Next(MaleFirstNames.Length)]} {last}"
                : $"{fullName}";

            if (age < 18)
            {
                emergencyName = $"{fullName} (Guardian: {emergencyName})";
            }

            string emergencyPhone;
            if (age < 18)
            {
                do
                {
                    emergencyPhone = GeneratePhone(random, "97");
                }
                while (emergencyPhone == phone);
            }
            else
            {
                emergencyPhone = phone;
            }

            var index = patients.Count + 1;
            var id = DeterministicId($"patient:{index:D3}");
            var existing = await collection.Find(p => p.Id == id).FirstOrDefaultAsync();

            if (existing is null)
            {
                var registeredOn = DateTime.SpecifyKind(
                    anchorDate.AddDays(-(30 + random.Next(335))).ToDateTime(new TimeOnly(10, 0)),
                    DateTimeKind.Utc);
                existing = new Patient
                {
                    Id = id,
                    UHID = $"SNJ-2026-{index:D6}",
                    FullName = fullName,
                    Gender = gender,
                    DateOfBirth = DateTime.SpecifyKind(dob.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc),
                    Phone = phone,
                    Address = address,
                    BloodGroup = blood,
                    EmergencyContact = new EmergencyContact
                    {
                        Name = emergencyName,
                        Phone = emergencyPhone
                    },
                    Allergies = allergy,
                    RegisteredOn = registeredOn,
                    CreatedAt = registeredOn,
                    UpdatedAt = registeredOn
                };
                await collection.InsertOneAsync(existing);
            }

            patients.Add(existing);
        }

        return patients;
    }

    // ---------------------------------------------------------------------
    // Appointments and clinical content
    // ---------------------------------------------------------------------
    private sealed record ClinicalSeed(
        string Complaint,
        string Diagnosis,
        string Advice,
        (string Name, string Dosage, string Frequency, int Days, string Instructions)[] Medicines);

    private static readonly Dictionary<string, ClinicalSeed> ClinicalSeeds = new(StringComparer.Ordinal)
    {
        ["GEN"] = new(
            "Fever and dry cough for 3 days",
            "Acute viral upper respiratory tract infection",
            "Warm fluids, steam inhalation, review if fever persists beyond 3 days.",
            new[]
            {
                ("Paracetamol 500 mg", "1-0-1 after food", "Twice daily", 5, "1-0-1 after food x 5 days"),
                ("Cetirizine 10 mg", "0-0-1 after food", "Once at night", 5, "0-0-1 after food x 5 days")
            }),
        ["PED"] = new(
            "Viral fever and poor appetite",
            "Acute febrile illness, viral",
            "Tepid sponging, encourage oral fluids, review in 48 hours if fever persists.",
            new[]
            {
                ("Paracetamol 500 mg", "SOS after food", "As needed", 3, "SOS after food x 3 days"),
                ("ORS", "As tolerated", "After each loose stool", 5, "As tolerated x 5 days")
            }),
        ["CAR"] = new(
            "Chest discomfort on exertion and hypertension follow-up",
            "Stable angina with essential hypertension",
            "Low-salt diet, regular walking, monitor blood pressure twice daily.",
            new[]
            {
                ("Amlodipine 5 mg", "1-0-0 after food", "Once daily morning", 30, "1-0-0 after food x 30 days")
            }),
        ["ORT"] = new(
            "Knee pain and stiffness for 2 months",
            "Primary osteoarthritis of knee",
            "Quadriceps strengthening exercises, avoid squatting, weight reduction advised.",
            new[]
            {
                ("Paracetamol 500 mg", "1-0-1 after food", "Twice daily", 7, "1-0-1 after food x 7 days")
            }),
        ["OBG"] = new(
            "Antenatal check-up, 24 weeks gestation",
            "Normal pregnancy, second trimester",
            "Iron and calcium supplementation, next antenatal visit in 4 weeks.",
            new[]
            {
                ("Pantoprazole 40 mg", "1-0-0 before food", "Once daily", 14, "1-0-0 before food x 14 days")
            }),
        ["SUR"] = new(
            "Post-operative wound review",
            "Healing surgical wound, no signs of infection",
            "Keep wound clean and dry, review for suture removal in 5 days.",
            new[]
            {
                ("Amoxicillin 500 mg", "1-1-1 after food", "Thrice daily", 5, "1-1-1 after food x 5 days")
            }),
        ["NEU"] = new(
            "Recurrent headache with dizziness",
            "Tension-type headache with vestibular migraine",
            "Sleep hygiene, avoid triggers, maintain headache diary.",
            new[]
            {
                ("Paracetamol 500 mg", "1-0-1 after food", "Twice daily", 5, "1-0-1 after food x 5 days")
            }),
        ["GAS"] = new(
            "Epigastric pain and acid reflux",
            "Gastro-oesophageal reflux disease",
            "Avoid late meals and spicy food, elevate head of bed.",
            new[]
            {
                ("Pantoprazole 40 mg", "1-0-0 before food", "Once daily", 14, "1-0-0 before food x 14 days")
            }),
        ["PUL"] = new(
            "Breathlessness and wheeze",
            "Bronchial asthma, mild persistent",
            "Avoid dust and smoke, use inhaler as prescribed, review in 2 weeks.",
            new[]
            {
                ("Cetirizine 10 mg", "0-0-1 after food", "Once at night", 5, "0-0-1 after food x 5 days")
            }),
        ["NEP"] = new(
            "Swelling and frothy urine",
            "Chronic kidney disease stage 2 with proteinuria",
            "Restrict salt, monitor blood pressure and urine output.",
            new[]
            {
                ("Amlodipine 5 mg", "1-0-0 after food", "Once daily", 30, "1-0-0 after food x 30 days")
            }),
        ["URO"] = new(
            "Burning micturition and frequency",
            "Uncomplicated urinary tract infection",
            "Increase water intake, complete antibiotic course, review with urine culture.",
            new[]
            {
                ("Amoxicillin 500 mg", "1-1-1 after food", "Thrice daily", 5, "1-1-1 after food x 5 days")
            }),
        ["ENT"] = new(
            "Sore throat and nasal blockage",
            "Acute pharyngitis with allergic rhinitis",
            "Steam inhalation, avoid cold drinks and dust exposure.",
            new[]
            {
                ("Amoxicillin 500 mg", "1-1-1 after food", "Thrice daily", 5, "1-1-1 after food x 5 days"),
                ("Cetirizine 10 mg", "0-0-1 after food", "Once at night", 5, "0-0-1 after food x 5 days")
            }),
        ["OPH"] = new(
            "Redness and itching in both eyes",
            "Allergic conjunctivitis",
            "Avoid eye rubbing, use sunglasses outdoors, review if vision blurs.",
            new[]
            {
                ("Cetirizine 10 mg", "0-0-1 after food", "Once at night", 5, "0-0-1 after food x 5 days")
            }),
        ["DER"] = new(
            "Itchy rash over arms and neck",
            "Atopic dermatitis",
            "Use mild soap, apply moisturiser twice daily, avoid scratching.",
            new[]
            {
                ("Cetirizine 10 mg", "0-0-1 after food", "Once at night", 7, "0-0-1 after food x 7 days")
            }),
        ["PSY"] = new(
            "Low mood and disturbed sleep for 1 month",
            "Mild depressive episode with insomnia",
            "Regular sleep schedule, relaxation exercises, review in 2 weeks.",
            new[]
            {
                ("Cetirizine 10 mg", "0-0-1 after food", "Once at night", 7, "0-0-1 after food x 7 days")
            }),
        ["DEN"] = new(
            "Toothache and sensitivity to cold",
            "Dental caries with pulpitis",
            "Maintain oral hygiene, avoid very cold and sweet food.",
            new[]
            {
                ("Amoxicillin 500 mg", "1-1-1 after food", "Thrice daily", 5, "1-1-1 after food x 5 days"),
                ("Paracetamol 500 mg", "1-0-1 after food", "Twice daily", 5, "1-0-1 after food x 5 days")
            }),
        ["ONC"] = new(
            "Follow-up after chemotherapy cycle",
            "Oncology follow-up, chemotherapy tolerance review",
            "Report fever or vomiting immediately, maintain hydration and nutrition.",
            new[]
            {
                ("Pantoprazole 40 mg", "1-0-0 before food", "Once daily", 14, "1-0-0 before food x 14 days")
            }),
        ["PHY"] = new(
            "Lower back pain after lifting weight",
            "Mechanical low back pain",
            "Physiotherapy exercises, avoid bending forward, heat fomentation advised.",
            new[]
            {
                ("Paracetamol 500 mg", "1-0-1 after food", "Twice daily", 5, "1-0-1 after food x 5 days")
            })
    };

    private async Task SeedAppointmentsAsync(
        DateOnly anchorDate,
        TimeZoneInfo timeZone,
        Dictionary<string, Department> departments,
        Dictionary<string, Doctor> doctors,
        List<Patient> patients,
        DateTime utcNow)
    {
        var appointments = _database.GetCollection<Appointment>(CollectionNames.Appointments);
        var records = _database.GetCollection<MedicalRecord>(CollectionNames.MedicalRecords);
        var prescriptions = _database.GetCollection<Prescription>(CollectionNames.Prescriptions);
        var invoices = _database.GetCollection<Invoice>(CollectionNames.Invoices);

        var doctorRows = DoctorSeed.ToDictionary(row => row.Name, StringComparer.Ordinal);
        var opdDoctors = doctors
            .Where(pair => departments[pair.Value.DepartmentCode].Type == "OPD")
            .Select(pair => (Doctor: pair.Value, Row: doctorRows[pair.Key]))
            .OrderBy(item => item.Doctor.Id, StringComparer.Ordinal)
            .ToList();

        var patientList = patients;
        var patientCounts = patientList.ToDictionary(p => p.Id, _ => 0, StringComparer.Ordinal);
        var patientCursor = new DeterministicRandom(20260101);
        var holidayKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            "01-26", "08-15", "10-02", "12-25"
        };

        for (var offset = -14; offset <= 14; offset++)
        {
            var date = anchorDate.AddDays(offset);

            if (date.DayOfWeek == DayOfWeek.Sunday
                || holidayKeys.Contains($"{date.Month:D2}-{date.Day:D2}"))
            {
                continue;
            }

            var dayRandom = new DeterministicRandom(20260101 + offset * 977);
            var target = offset < 0 ? 8 + dayRandom.Next(5)
                : offset == 0 ? 9
                : 5 + dayRandom.Next(4);

            var slots = BuildAvailableSlots(date, opdDoctors, doctorRows, timeZone);
            Shuffle(slots, dayRandom);

            var chosen = new List<(Doctor Doctor, DoctorSeedRow Row, DateOnly Date, DateTime StartUtc, DateTime EndUtc)>();
            var chosenPatients = new Dictionary<string, Patient>(StringComparer.Ordinal);
            var usedSlots = new HashSet<string>(StringComparer.Ordinal);
            var patientUsedOnDay = new HashSet<string>(StringComparer.Ordinal);

            foreach (var slot in slots)
            {
                if (chosen.Count >= target)
                {
                    break;
                }

                var slotKey = $"{slot.Doctor.Id}|{slot.StartUtc:O}";
                if (!usedSlots.Add(slotKey))
                {
                    continue;
                }

                Patient? picked = null;
                for (var tries = 0; tries < patientList.Count; tries++)
                {
                    var candidate = patientList[patientCursor.Next(patientList.Count)];
                    if (patientCounts[candidate.Id] >= 3
                        || patientUsedOnDay.Contains(candidate.Id))
                    {
                        continue;
                    }

                    picked = candidate;
                    break;
                }

                if (picked is null)
                {
                    break;
                }

                patientUsedOnDay.Add(picked.Id);
                patientCounts[picked.Id]++;
                chosen.Add((slot.Doctor, slot.Row, date, slot.StartUtc, slot.EndUtc));
                chosenPatients[slotKey] = picked;
            }

            chosen = chosen.OrderBy(item => item.StartUtc).ToList();
            var tokenCounters = new Dictionary<string, int>(StringComparer.Ordinal);

            for (var index = 0; index < chosen.Count; index++)
            {
                var item = chosen[index];
                var slotKey = $"{item.Doctor.Id}|{item.StartUtc:O}";
                var patient = chosenPatients[slotKey];
                var dateKey = date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
                var patientKey = patient.Id;
                var appointmentKey = $"appointment:{dateKey}:{item.Doctor.Id}:{item.StartUtc:HH:mm}";
                var appointmentId = DeterministicId(appointmentKey);

                if (await appointments.Find(a => a.Id == appointmentId).AnyAsync())
                {
                    continue;
                }

                tokenCounters.TryGetValue(item.Doctor.Id, out var token);
                token++;
                tokenCounters[item.Doctor.Id] = token;

                var status = ResolveStatus(offset, index);
                var type = ResolveType(index, item.Row.Dept);
                var fee = type == AppointmentTypes.FollowUp
                    ? Math.Round(item.Doctor.ConsultationFee * 0.5m, 2, MidpointRounding.AwayFromZero)
                    : item.Doctor.ConsultationFee;

                var mode = new[] { PaymentModes.Cash, PaymentModes.Upi, PaymentModes.Card, PaymentModes.Insurance }[index % 4];
                var paymentStatus = status == AppointmentStatuses.Completed
                    ? PaymentStatuses.Paid
                    : status == AppointmentStatuses.Cancelled && index % 2 == 0
                        ? PaymentStatuses.Refunded
                        : PaymentStatuses.Pending;

                var appointment = new Appointment
                {
                    Id = appointmentId,
                    PatientId = patient.Id,
                    DoctorId = item.Doctor.Id,
                    StartTime = item.StartUtc,
                    EndTime = item.EndUtc,
                    Status = status,
                    Type = type,
                    TokenNumber = token,
                    Reason = ClinicalSeeds[item.Row.Dept].Complaint,
                    Fee = fee,
                    PaymentMode = paymentStatus == PaymentStatuses.Pending ? null : (status == AppointmentStatuses.Completed ? mode : PaymentModes.Cash),
                    PaymentStatus = paymentStatus,
                    CheckedInAt = status is AppointmentStatuses.CheckedIn or AppointmentStatuses.InConsultation or AppointmentStatuses.Completed
                        ? item.StartUtc.AddMinutes(-10)
                        : null,
                    ConsultationStartedAt = status is AppointmentStatuses.InConsultation or AppointmentStatuses.Completed
                        ? item.StartUtc
                        : null,
                    CompletedAt = status == AppointmentStatuses.Completed
                        ? item.EndUtc
                        : null,
                    CreatedAt = item.StartUtc.AddDays(-2),
                    UpdatedAt = item.EndUtc
                };

                if (status is AppointmentStatuses.CheckedIn or AppointmentStatuses.InConsultation or AppointmentStatuses.Completed)
                {
                    appointment.Vitals = new Vitals
                    {
                        BloodPressure = $"{110 + (index * 7) % 30}/{70 + (index * 5) % 15} mmHg",
                        Pulse = 68 + (index * 11) % 30,
                        TemperatureC = 36.5m + (index % 4) * 0.3m,
                        SpO2 = 96 + (index % 4),
                        WeightKg = 45m + (index * 13) % 45,
                        RecordedAt = item.StartUtc.AddMinutes(-5)
                    };
                }

                if (status == AppointmentStatuses.Cancelled)
                {
                    appointment.CancelledReason = index % 2 == 0 ? "Patient requested cancellation" : "Doctor unavailable due to emergency";
                }

                await appointments.InsertOneAsync(appointment);

                if (status != AppointmentStatuses.Completed)
                {
                    continue;
                }

                var clinical = ClinicalSeeds[item.Row.Dept];
                var recordId = DeterministicId(appointmentKey + ":record");
                var record = new MedicalRecord
                {
                    Id = recordId,
                    PatientId = patient.Id,
                    DoctorId = item.Doctor.Id,
                    AppointmentId = appointmentId,
                    ChiefComplaint = clinical.Complaint,
                    Diagnosis = clinical.Diagnosis,
                    Advice = clinical.Advice,
                    Symptoms = clinical.Complaint,
                    Notes = clinical.Diagnosis,
                    FollowUpDate = item.EndUtc.AddDays(7),
                    VisitDate = item.StartUtc,
                    CreatedAt = item.EndUtc,
                    UpdatedAt = item.EndUtc
                };
                await records.InsertOneAsync(record);

                var prescriptionId = DeterministicId(appointmentKey + ":prescription");
                await prescriptions.InsertOneAsync(new Prescription
                {
                    Id = prescriptionId,
                    PatientId = patient.Id,
                    DoctorId = item.Doctor.Id,
                    MedicalRecordId = recordId,
                    Items = clinical.Medicines
                        .Select(medicine => new PrescriptionItem
                        {
                            MedicineName = medicine.Name,
                            Dosage = medicine.Dosage,
                            Frequency = medicine.Frequency,
                            DurationDays = medicine.Days,
                            Instructions = medicine.Instructions
                        })
                        .ToList(),
                    CreatedAt = item.EndUtc,
                    UpdatedAt = item.EndUtc
                });

                var invoiceId = DeterministicId(appointmentKey + ":invoice");
                await invoices.InsertOneAsync(new Invoice
                {
                    Id = invoiceId,
                    PatientId = patient.Id,
                    AppointmentId = appointmentId,
                    Items = new List<InvoiceItem>
                    {
                        new()
                        {
                            Description = $"Consultation - {departments[item.Row.Dept].Name}",
                            Quantity = 1,
                            UnitPrice = fee
                        }
                    },
                    TaxPercent = 0m,
                    TaxAmount = 0m,
                    TotalAmount = fee,
                    Status = InvoiceStatuses.Paid,
                    PaymentMethod = mode,
                    PaidAt = item.EndUtc,
                    CreatedAt = item.EndUtc,
                    UpdatedAt = item.EndUtc
                });
            }
        }
    }

    private static string ResolveStatus(int offset, int index)
    {
        if (offset < 0)
        {
            if (offset == -3 && index == 0) return AppointmentStatuses.Cancelled;
            if (offset == -6 && index == 0) return AppointmentStatuses.NoShow;
            if (offset == -10 && index == 1) return AppointmentStatuses.Cancelled;
            return AppointmentStatuses.Completed;
        }

        if (offset == 0)
        {
            if (index <= 2) return AppointmentStatuses.Completed;
            if (index == 3) return AppointmentStatuses.InConsultation;
            if (index == 4) return AppointmentStatuses.CheckedIn;
            if (index == 5) return AppointmentStatuses.NoShow;
            return AppointmentStatuses.Scheduled;
        }

        return AppointmentStatuses.Scheduled;
    }

    private static string ResolveType(int index, string deptCode)
    {
        if (index % 7 == 3)
        {
            return AppointmentTypes.FollowUp;
        }

        if (index % 5 == 0)
        {
            return AppointmentTypes.WalkIn;
        }

        return index % 2 == 0 ? AppointmentTypes.Online : AppointmentTypes.Phone;
    }

    private static List<(Doctor Doctor, DoctorSeedRow Row, DateTime StartUtc, DateTime EndUtc)> BuildAvailableSlots(
        DateOnly date,
        List<(Doctor Doctor, DoctorSeedRow Row)> opdDoctors,
        Dictionary<string, DoctorSeedRow> doctorRows,
        TimeZoneInfo timeZone)
    {
        var result = new List<(Doctor, DoctorSeedRow, DateTime, DateTime)>();
        var dayOfWeek = (int)date.DayOfWeek;

        foreach (var item in opdDoctors)
        {
            var row = item.Row;
            if (dayOfWeek == 0 || dayOfWeek == row.WeeklyOff)
            {
                continue;
            }

            var slotMinutes = Math.Clamp(item.Doctor.SlotMinutes, 10, 120);
            var sessions = new List<(string Start, string End)>
            {
                ("09:00", "13:00")
            };

            if (row.Dept is "GEN" or "PED")
            {
                sessions.Add(("16:00", "20:00"));
            }
            else if (row.Dept != "RAD")
            {
                sessions.Add(("16:00", "19:00"));
            }

            foreach (var session in sessions)
            {
                var start = date.ToDateTime(TimeOnly.Parse(session.Start));
                var end = date.ToDateTime(TimeOnly.Parse(session.End));
                var cursor = start;

                while (cursor.AddMinutes(slotMinutes) <= end)
                {
                    var startUtc = TimeZoneInfo.ConvertTimeToUtc(
                        DateTime.SpecifyKind(cursor, DateTimeKind.Unspecified),
                        timeZone);
                    var endUtc = TimeZoneInfo.ConvertTimeToUtc(
                        DateTime.SpecifyKind(cursor.AddMinutes(slotMinutes), DateTimeKind.Unspecified),
                        timeZone);
                    result.Add((item.Doctor, row, startUtc, endUtc));
                    cursor = cursor.AddMinutes(slotMinutes);
                }
            }
        }

        _ = doctorRows;
        return result;
    }

    private static void Shuffle<T>(IList<T> list, DeterministicRandom random)
    {
        for (var i = list.Count - 1; i > 0; i--)
        {
            var j = random.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    // ---------------------------------------------------------------------
    // Helpers
    // ---------------------------------------------------------------------
    private static string DeterministicId(string key)
    {
        var hash = SHA1.HashData(Encoding.UTF8.GetBytes(key));
        var bytes = hash.AsSpan(0, 12).ToArray();
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private static string ToEmail(string fullName)
    {
        var parts = fullName
            .ToLowerInvariant()
            .Replace(".", string.Empty, StringComparison.Ordinal)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return string.Join(".", parts) + "@sanjeevani.example";
    }

    private async Task MigrateLegacyBrandingAsync()
    {
        var users = _database.GetCollection<User>(CollectionNames.Users);
        var legacyUsers = await users
            .Find(Builders<User>.Filter.Regex(
                user => user.Email,
                new BsonRegularExpression("@ssmh\\.example$", "i")))
            .ToListAsync();

        foreach (var user in legacyUsers)
        {
            var email = user.Email.Replace("@ssmh.example", "@sanjeevani.example", StringComparison.OrdinalIgnoreCase);
            await users.UpdateOneAsync(
                existing => existing.Id == user.Id,
                Builders<User>.Update.Set(existing => existing.Email, email));
        }

        var doctors = _database.GetCollection<Doctor>(CollectionNames.Doctors);
        var legacyDoctors = await doctors
            .Find(Builders<Doctor>.Filter.Regex(
                doctor => doctor.Email,
                new BsonRegularExpression("@ssmh\\.example$", "i")))
            .ToListAsync();

        foreach (var doctor in legacyDoctors)
        {
            var email = doctor.Email.Replace("@ssmh.example", "@sanjeevani.example", StringComparison.OrdinalIgnoreCase);
            await doctors.UpdateOneAsync(
                existing => existing.Id == doctor.Id,
                Builders<Doctor>.Update.Set(existing => existing.Email, email));
        }

        var patients = _database.GetCollection<Patient>(CollectionNames.Patients);
        var legacyPatients = await patients
            .Find(Builders<Patient>.Filter.Regex(
                patient => patient.UHID,
                new BsonRegularExpression("^SSMH-", "i")))
            .ToListAsync();

        foreach (var patient in legacyPatients)
        {
            var uhid = "SNJ-" + patient.UHID[5..];
            await patients.UpdateOneAsync(
                existing => existing.Id == patient.Id,
                Builders<Patient>.Update.Set(existing => existing.UHID, uhid));
        }

        if (legacyUsers.Count > 0 || legacyDoctors.Count > 0 || legacyPatients.Count > 0)
        {
            _logger.LogInformation(
                "Migrated legacy branding for {UserCount} users, {DoctorCount} doctors, and {PatientCount} patients.",
                legacyUsers.Count,
                legacyDoctors.Count,
                legacyPatients.Count);
        }
    }

    private static string GeneratePhone(DeterministicRandom random, string prefix)
    {
        var digits = new StringBuilder(prefix);
        digits.Append((char)('6' + random.Next(4)));
        while (digits.Length < 10)
        {
            digits.Append((char)('0' + random.Next(10)));
        }

        return "+91" + digits;
    }

    private static TimeZoneInfo ResolveTimeZone(string? timeZoneId)
    {
        var id = string.IsNullOrWhiteSpace(timeZoneId) ? DefaultTimeZone : timeZoneId;

        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(id);
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.FindSystemTimeZoneById(DefaultTimeZone);
        }
        catch (InvalidTimeZoneException)
        {
            return TimeZoneInfo.FindSystemTimeZoneById(DefaultTimeZone);
        }
    }

    /// <summary>Deterministic SplitMix64 PRNG, stable across runtimes (seed 20260101).</summary>
    private sealed class DeterministicRandom
    {
        private ulong _state;

        public DeterministicRandom(long seed)
        {
            _state = unchecked((ulong)seed);
        }

        public int Next(int maxExclusive)
        {
            if (maxExclusive <= 0)
            {
                return 0;
            }

            return (int)(NextUInt64() % (ulong)maxExclusive);
        }

        private ulong NextUInt64()
        {
            unchecked
            {
                _state += 0x9E3779B97F4A7C15UL;
                var z = _state;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }
        }
    }
}
