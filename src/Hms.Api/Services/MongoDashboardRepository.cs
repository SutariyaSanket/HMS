using Hms.Api.Models;
using MongoDB.Driver;

namespace Hms.Api.Services;

public class MongoDashboardRepository : IDashboardRepository
{
    private static readonly string[] KnownStatuses =
    {
        AppointmentStatuses.Scheduled,
        AppointmentStatuses.Completed,
        AppointmentStatuses.Cancelled,
        AppointmentStatuses.NoShow
    };

    private readonly IMongoCollection<Patient> _patients;
    private readonly IMongoCollection<Doctor> _doctors;
    private readonly IMongoCollection<Appointment> _appointments;
    private readonly IMongoCollection<Invoice> _invoices;

    public MongoDashboardRepository(IMongoDatabase database)
    {
        _patients = database.GetCollection<Patient>(CollectionNames.Patients);
        _doctors = database.GetCollection<Doctor>(CollectionNames.Doctors);
        _appointments = database.GetCollection<Appointment>(CollectionNames.Appointments);
        _invoices = database.GetCollection<Invoice>(CollectionNames.Invoices);
    }

    public Task<long> CountPatientsAsync()
    {
        return _patients.CountDocumentsAsync(Builders<Patient>.Filter.Empty);
    }

    public Task<long> CountDoctorsAsync()
    {
        return _doctors.CountDocumentsAsync(Builders<Doctor>.Filter.Empty);
    }

    public Task<long> CountAppointmentsAsync(
        string? doctorId,
        DateTime? fromUtc,
        DateTime? toUtc,
        IReadOnlyCollection<string>? statuses)
    {
        var filters = new List<FilterDefinition<Appointment>>();

        if (!string.IsNullOrWhiteSpace(doctorId))
        {
            filters.Add(Builders<Appointment>.Filter.Eq(appointment => appointment.DoctorId, doctorId));
        }

        if (fromUtc.HasValue)
        {
            filters.Add(Builders<Appointment>.Filter.Gte(
                appointment => appointment.StartTime,
                fromUtc.Value));
        }

        if (toUtc.HasValue)
        {
            filters.Add(Builders<Appointment>.Filter.Lt(
                appointment => appointment.StartTime,
                toUtc.Value));
        }

        if (statuses is not null && statuses.Count > 0)
        {
            filters.Add(Builders<Appointment>.Filter.In(
                appointment => appointment.Status,
                statuses));
        }

        var filter = filters.Count == 0
            ? Builders<Appointment>.Filter.Empty
            : Builders<Appointment>.Filter.And(filters);

        return _appointments.CountDocumentsAsync(filter);
    }

    public async Task<Dictionary<string, long>> CountAppointmentsByStatusAsync(string? doctorId)
    {
        var counts = new Dictionary<string, long>();

        foreach (var status in KnownStatuses)
        {
            counts[status] = await CountAppointmentsAsync(
                doctorId,
                fromUtc: null,
                toUtc: null,
                statuses: new[] { status });
        }

        return counts;
    }

    public Task<List<Invoice>> ListPaidInvoicesAsync(DateTime fromUtc, DateTime toUtc)
    {
        var filter = Builders<Invoice>.Filter.And(
            Builders<Invoice>.Filter.Eq(invoice => invoice.Status, InvoiceStatuses.Paid),
            Builders<Invoice>.Filter.Gte(invoice => invoice.PaidAt, (DateTime?)fromUtc),
            Builders<Invoice>.Filter.Lt(invoice => invoice.PaidAt, (DateTime?)toUtc));

        return _invoices.Find(filter).ToListAsync();
    }
}
