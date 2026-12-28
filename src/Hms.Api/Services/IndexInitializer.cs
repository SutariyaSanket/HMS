using Hms.Api.Models;
using MongoDB.Driver;

namespace Hms.Api.Services;

public class IndexInitializer
{
    private readonly IMongoDatabase _database;
    private readonly ILogger<IndexInitializer> _logger;

    public IndexInitializer(IMongoDatabase database, ILogger<IndexInitializer> logger)
    {
        _database = database;
        _logger = logger;
    }

    public async Task EnsureIndexesAsync()
    {
        await _database.GetCollection<RevokedSession>("revokedSessions").Indexes.CreateOneAsync(
            new CreateIndexModel<RevokedSession>(Builders<RevokedSession>.IndexKeys.Ascending(x => x.ExpiresAt),
                new CreateIndexOptions { ExpireAfter = TimeSpan.Zero }));
        var emergencies = _database.GetCollection<EmergencyRequest>(CollectionNames.EmergencyRequests);
        await emergencies.Indexes.CreateOneAsync(new CreateIndexModel<EmergencyRequest>(
            Builders<EmergencyRequest>.IndexKeys.Ascending(x => x.CreatedBy).Ascending(x => x.RequestKey),
            new CreateIndexOptions { Unique = true, Name = "ux_emergency_actor_request" }));
        await emergencies.Indexes.CreateOneAsync(new CreateIndexModel<EmergencyRequest>(
            Builders<EmergencyRequest>.IndexKeys.Ascending(x => x.PatientId).Descending(x => x.CreatedAt)));
        var users = _database.GetCollection<User>(CollectionNames.Users);
        await users.Indexes.CreateOneAsync(new CreateIndexModel<User>(
            Builders<User>.IndexKeys.Ascending(user => user.Email),
            new CreateIndexOptions { Unique = true, Name = "ux_users_email" }));

        var departments = _database.GetCollection<Department>(CollectionNames.Departments);
        await departments.Indexes.CreateOneAsync(new CreateIndexModel<Department>(
            Builders<Department>.IndexKeys.Ascending(department => department.Name),
            new CreateIndexOptions { Unique = true, Name = "ux_departments_name" }));
        await departments.Indexes.CreateOneAsync(new CreateIndexModel<Department>(
            Builders<Department>.IndexKeys.Ascending(department => department.Code),
            new CreateIndexOptions<Department>
            {
                Name = "ux_departments_code",
                Unique = true,
                PartialFilterExpression = Builders<Department>.Filter.Gt(department => department.Code, string.Empty)
            }));

        var patients = _database.GetCollection<Patient>(CollectionNames.Patients);
        await patients.Indexes.CreateOneAsync(new CreateIndexModel<Patient>(
            Builders<Patient>.IndexKeys.Ascending(patient => patient.UHID),
            new CreateIndexOptions<Patient>
            {
                Name = "ux_patients_uhid",
                Unique = true,
                PartialFilterExpression = Builders<Patient>.Filter.Gt(patient => patient.UHID, string.Empty)
            }));
        await patients.Indexes.CreateOneAsync(new CreateIndexModel<Patient>(
            Builders<Patient>.IndexKeys.Ascending(patient => patient.Phone),
            new CreateIndexOptions { Name = "ix_patients_phone" }));

        var doctors = _database.GetCollection<Doctor>(CollectionNames.Doctors);
        await doctors.Indexes.CreateOneAsync(new CreateIndexModel<Doctor>(
            Builders<Doctor>.IndexKeys.Ascending(doctor => doctor.RegistrationNo),
            new CreateIndexOptions<Doctor>
            {
                Name = "ux_doctors_registration",
                Unique = true,
                PartialFilterExpression = Builders<Doctor>.Filter.Gt(doctor => doctor.RegistrationNo, string.Empty)
            }));

        var schedules = _database.GetCollection<DoctorSchedule>(CollectionNames.DoctorSchedules);
        await schedules.Indexes.CreateOneAsync(new CreateIndexModel<DoctorSchedule>(
            Builders<DoctorSchedule>.IndexKeys
                .Ascending(schedule => schedule.DoctorId)
                .Ascending(schedule => schedule.DayOfWeek),
            new CreateIndexOptions { Unique = true, Name = "ux_doctor_schedules_doctor_day" }));

        var leaves = _database.GetCollection<DoctorLeave>(CollectionNames.DoctorLeaves);
        await leaves.Indexes.CreateOneAsync(new CreateIndexModel<DoctorLeave>(
            Builders<DoctorLeave>.IndexKeys
                .Ascending(leave => leave.DoctorId)
                .Ascending(leave => leave.Date),
            new CreateIndexOptions { Unique = true, Name = "ux_doctor_leaves_doctor_date" }));

        var holidays = _database.GetCollection<Holiday>(CollectionNames.Holidays);
        await holidays.Indexes.CreateOneAsync(new CreateIndexModel<Holiday>(
            Builders<Holiday>.IndexKeys.Ascending(holiday => holiday.Date),
            new CreateIndexOptions { Name = "ix_holidays_date" }));

        var appointments = _database.GetCollection<Appointment>(CollectionNames.Appointments);
        await appointments.Indexes.CreateOneAsync(new CreateIndexModel<Appointment>(
            Builders<Appointment>.IndexKeys
                .Ascending(appointment => appointment.DoctorId)
                .Ascending(appointment => appointment.StartTime),
            new CreateIndexOptions { Name = "ix_appointments_doctor_start" }));
        await appointments.Indexes.CreateOneAsync(new CreateIndexModel<Appointment>(
            Builders<Appointment>.IndexKeys
                .Ascending(appointment => appointment.DoctorId)
                .Ascending(appointment => appointment.StartTime),
            new CreateIndexOptions<Appointment>
            {
                Name = "ux_appointments_doctor_start_active",
                Unique = true,
                PartialFilterExpression = Builders<Appointment>.Filter.In(
                    appointment => appointment.Status,
                    AppointmentActiveStatuses.All)
            }));
        await appointments.Indexes.CreateOneAsync(new CreateIndexModel<Appointment>(
            Builders<Appointment>.IndexKeys
                .Ascending(appointment => appointment.PatientId)
                .Ascending(appointment => appointment.StartTime),
            new CreateIndexOptions { Name = "ix_appointments_patient_start" }));

        var medicalRecords = _database.GetCollection<MedicalRecord>(CollectionNames.MedicalRecords);
        await medicalRecords.Indexes.CreateOneAsync(new CreateIndexModel<MedicalRecord>(
            Builders<MedicalRecord>.IndexKeys.Ascending(record => record.PatientId),
            new CreateIndexOptions { Name = "ix_medical_records_patient" }));

        var prescriptions = _database.GetCollection<Prescription>(CollectionNames.Prescriptions);
        await prescriptions.Indexes.CreateOneAsync(new CreateIndexModel<Prescription>(
            Builders<Prescription>.IndexKeys.Ascending(prescription => prescription.PatientId),
            new CreateIndexOptions { Name = "ix_prescriptions_patient" }));

        var invoices = _database.GetCollection<Invoice>(CollectionNames.Invoices);
        await invoices.Indexes.CreateOneAsync(new CreateIndexModel<Invoice>(
            Builders<Invoice>.IndexKeys.Ascending(invoice => invoice.PatientId),
            new CreateIndexOptions { Name = "ix_invoices_patient" }));

        await appointments.Indexes.CreateOneAsync(new CreateIndexModel<Appointment>(
            Builders<Appointment>.IndexKeys.Ascending(x => x.TokenKey),
            new CreateIndexOptions { Name = "ux_appointment_daily_token", Sparse = true, Unique = true }));
        await patients.Indexes.CreateOneAsync(new CreateIndexModel<Patient>(
            Builders<Patient>.IndexKeys.Ascending(x => x.UserId),
            new CreateIndexOptions<Patient> { Name = "ux_patient_account", Unique = true,
                PartialFilterExpression = Builders<Patient>.Filter.Gt(x => x.UserId, "") }));
        await _database.GetCollection<Investigation>("investigations").Indexes.CreateOneAsync(
            new CreateIndexModel<Investigation>(Builders<Investigation>.IndexKeys
                .Ascending(x => x.AppointmentId).Ascending(x => x.Name),
                new CreateIndexOptions { Unique = true, Name = "ux_investigation_order" }));
        await _database.GetCollection<Investigation>("investigations").Indexes.CreateOneAsync(
            new CreateIndexModel<Investigation>(Builders<Investigation>.IndexKeys
                .Ascending(x => x.ReleasedAt).Ascending(x => x.CreatedAt),
                new CreateIndexOptions { Name = "ix_investigation_pending" }));
        await invoices.Indexes.CreateOneAsync(new CreateIndexModel<Invoice>(
            Builders<Invoice>.IndexKeys.Ascending(x => x.AppointmentId),
            new CreateIndexOptions<Invoice> { Name = "ux_visit_invoice", Unique = true,
                PartialFilterExpression = Builders<Invoice>.Filter.Gt(x => x.AppointmentId, "") }));
        await medicalRecords.Indexes.CreateOneAsync(new CreateIndexModel<MedicalRecord>(
            Builders<MedicalRecord>.IndexKeys.Ascending(x => x.AppointmentId),
            new CreateIndexOptions<MedicalRecord> { Name = "ux_visit_record", Unique = true,
                PartialFilterExpression = Builders<MedicalRecord>.Filter.Gt(x => x.AppointmentId, "") }));

        _logger.LogInformation("MongoDB indexes ensured.");
    }
}
