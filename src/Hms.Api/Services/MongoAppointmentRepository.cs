using Hms.Api.Models;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Hms.Api.Services;

public class MongoAppointmentRepository : IAppointmentRepository
{
    private readonly IMongoCollection<Appointment> _appointments;

    public MongoAppointmentRepository(IMongoDatabase database)
    {
        _appointments = database.GetCollection<Appointment>(CollectionNames.Appointments);
    }

    public Task<List<Appointment>> GetByDoctorAndRangeAsync(
        string doctorId,
        DateTime fromUtc,
        DateTime toUtc)
    {
        var filter = Builders<Appointment>.Filter.And(
            Builders<Appointment>.Filter.Eq(appointment => appointment.DoctorId, doctorId),
            Builders<Appointment>.Filter.Ne(
                appointment => appointment.Status,
                AppointmentStatuses.Cancelled),
            Builders<Appointment>.Filter.Gte(appointment => appointment.StartTime, fromUtc),
            Builders<Appointment>.Filter.Lt(appointment => appointment.StartTime, toUtc));

        return _appointments.Find(filter).ToListAsync();
    }

    public Task<Appointment?> FindByIdAsync(string id)
    {
        if (!ObjectId.TryParse(id, out _))
        {
            return Task.FromResult<Appointment?>(null);
        }

        return _appointments.Find(appointment => appointment.Id == id).FirstOrDefaultAsync()!;
    }

    public async Task<List<Appointment>> ListAsync(
        string? doctorId,
        string? patientId,
        DateTime? fromUtc,
        DateTime? toUtc,
        string? status,
        int skip,
        int limit)
    {
        return await _appointments
            .Find(BuildFilter(doctorId, patientId, fromUtc, toUtc, status))
            .SortBy(appointment => appointment.StartTime)
            .ThenBy(appointment => appointment.CreatedAt)
            .Skip(skip)
            .Limit(limit)
            .ToListAsync();
    }

    public Task<long> CountAsync(
        string? doctorId,
        string? patientId,
        DateTime? fromUtc,
        DateTime? toUtc,
        string? status)
    {
        return _appointments.CountDocumentsAsync(
            BuildFilter(doctorId, patientId, fromUtc, toUtc, status));
    }

    public async Task<bool> HasScheduledOrCompletedAppointmentAsync(
        string doctorId,
        string patientId)
    {
        var filter = Builders<Appointment>.Filter.And(
            Builders<Appointment>.Filter.Eq(appointment => appointment.DoctorId, doctorId),
            Builders<Appointment>.Filter.Eq(appointment => appointment.PatientId, patientId),
            Builders<Appointment>.Filter.In(
                appointment => appointment.Status,
                new[] { AppointmentStatuses.Scheduled, AppointmentStatuses.CheckedIn, AppointmentStatuses.InConsultation, AppointmentStatuses.Completed }));

        var count = await _appointments.CountDocumentsAsync(
            filter,
            new CountOptions { Limit = 1 });

        return count > 0;
    }

    public async Task<List<Appointment>> GetByPatientAndRangeAsync(
        string patientId,
        DateTime fromUtc,
        DateTime toUtc)
    {
        var filter = Builders<Appointment>.Filter.And(
            Builders<Appointment>.Filter.Eq(appointment => appointment.PatientId, patientId),
            Builders<Appointment>.Filter.Ne(appointment => appointment.Status, AppointmentStatuses.Cancelled),
            Builders<Appointment>.Filter.Ne(appointment => appointment.Status, AppointmentStatuses.Rescheduled),
            Builders<Appointment>.Filter.Gte(appointment => appointment.StartTime, fromUtc),
            Builders<Appointment>.Filter.Lt(appointment => appointment.StartTime, toUtc));

        return await _appointments.Find(filter).ToListAsync();
    }

    public async Task<int> GetMaxTokenForDoctorDayAsync(
        string doctorId,
        DateTime fromUtc,
        DateTime toUtc)
    {
        var filter = Builders<Appointment>.Filter.And(
            Builders<Appointment>.Filter.Eq(appointment => appointment.DoctorId, doctorId),
            Builders<Appointment>.Filter.Gte(appointment => appointment.StartTime, fromUtc),
            Builders<Appointment>.Filter.Lt(appointment => appointment.StartTime, toUtc));

        var appointment = await _appointments
            .Find(filter)
            .SortByDescending(existing => existing.TokenNumber)
            .Limit(1)
            .FirstOrDefaultAsync();

        return appointment?.TokenNumber ?? 0;
    }

    public async Task<long> FlagFutureAppointmentsForRescheduleAsync(
        string doctorId,
        DateTime fromUtc,
        DateTime? toUtc)
    {
        var filters = new List<FilterDefinition<Appointment>>
        {
            Builders<Appointment>.Filter.Eq(appointment => appointment.DoctorId, doctorId),
            Builders<Appointment>.Filter.Gte(appointment => appointment.StartTime, fromUtc),
            Builders<Appointment>.Filter.Ne(appointment => appointment.NeedsReschedule, true),
            Builders<Appointment>.Filter.In(
                appointment => appointment.Status,
                new[]
                {
                    AppointmentStatuses.Scheduled,
                    AppointmentStatuses.CheckedIn,
                    AppointmentStatuses.Rescheduled
                })
        };

        if (toUtc.HasValue)
        {
            filters.Add(Builders<Appointment>.Filter.Lt(
                appointment => appointment.StartTime,
                toUtc.Value));
        }

        var update = Builders<Appointment>.Update
            .Inc(appointment => appointment.Revision, 1)
            .Set(appointment => appointment.NeedsReschedule, true)
            .Set(appointment => appointment.UpdatedAt, DateTime.UtcNow);

        var result = await _appointments.UpdateManyAsync(
            Builders<Appointment>.Filter.And(filters),
            update);

        return result.ModifiedCount;
    }

    public async Task<List<Appointment>> ListByDoctorAndRangeAsync(
        string doctorId,
        DateTime fromUtc,
        DateTime toUtc)
    {
        var filter = Builders<Appointment>.Filter.And(
            Builders<Appointment>.Filter.Eq(appointment => appointment.DoctorId, doctorId),
            Builders<Appointment>.Filter.Gte(appointment => appointment.StartTime, fromUtc),
            Builders<Appointment>.Filter.Lt(appointment => appointment.StartTime, toUtc));

        return await _appointments.Find(filter).SortBy(a => a.StartTime).ToListAsync();
    }

    public Task<List<Appointment>> ListActiveForDoctorDayAsync(
        string doctorId,
        DateTime fromUtc,
        DateTime toUtc)
    {
        var filter = Builders<Appointment>.Filter.And(
            Builders<Appointment>.Filter.Eq(appointment => appointment.DoctorId, doctorId),
            Builders<Appointment>.Filter.In(
                appointment => appointment.Status,
                AppointmentActiveStatuses.All),
            Builders<Appointment>.Filter.Gte(appointment => appointment.StartTime, fromUtc),
            Builders<Appointment>.Filter.Lt(appointment => appointment.StartTime, toUtc));

        return _appointments.Find(filter).SortBy(appointment => appointment.TokenNumber).ToListAsync();
    }

    public Task<List<Appointment>> ListByDoctorAndDepartmentAsync(
        string doctorId,
        DateTime fromUtc,
        DateTime toUtc)
    {
        return ListByDoctorAndRangeAsync(doctorId, fromUtc, toUtc);
    }

    public Task InsertAsync(Appointment appointment)
    {
        return _appointments.InsertOneAsync(appointment);
    }

    public async Task UpdateAsync(Appointment appointment)
    {
        var revision = appointment.Revision;
        var filter = Builders<Appointment>.Filter;
        var expected = filter.Eq(x => x.Revision, revision);
        if (revision == 0) expected |= filter.Exists(x => x.Revision, false);
        appointment.UpdatedAt = DateTime.UtcNow;
        appointment.Revision++;
        var result = await _appointments.ReplaceOneAsync(filter.Eq(x => x.Id, appointment.Id) & expected, appointment);
        if (result.MatchedCount == 0)
            throw Middleware.ApiException.Conflict("The appointment changed. Refresh before retrying.");
    }

    public async Task<(List<Appointment> Items, long Total)> SearchAsync(string? doctorId, string? patientId,
        DateTime? fromUtc, DateTime? toUtc, string? status, string? search,
        List<string> matches, bool? needsReschedule, int skip, int limit)
    {
        var filter = BuildFilter(doctorId, patientId, fromUtc, toUtc, status);
        var f = Builders<Appointment>.Filter;
        if (needsReschedule.HasValue) filter &= f.Eq(x => x.NeedsReschedule, needsReschedule.Value);
        if (needsReschedule == true) filter &= f.In(x => x.Status, new[]
            { AppointmentStatuses.Scheduled, AppointmentStatuses.CheckedIn, AppointmentStatuses.Rescheduled });
        if (!string.IsNullOrWhiteSpace(search))
        {
            var match = f.In(x => x.PatientId, matches);
            if (ObjectId.TryParse(search, out _))
                match |= f.Eq(x => x.Id, search) | f.Eq(x => x.PatientId, search);
            filter &= match;
        }
        var items = await _appointments.Find(filter).SortBy(x => x.StartTime).ThenBy(x => x.Id)
            .Skip(skip).Limit(limit).ToListAsync();
        return (items, await _appointments.CountDocumentsAsync(filter));
    }

    private static FilterDefinition<Appointment> BuildFilter(
        string? doctorId,
        string? patientId,
        DateTime? fromUtc,
        DateTime? toUtc,
        string? status)
    {
        var filters = new List<FilterDefinition<Appointment>>();

        if (!string.IsNullOrWhiteSpace(doctorId))
        {
            filters.Add(Builders<Appointment>.Filter.Eq(appointment => appointment.DoctorId, doctorId));
        }

        if (!string.IsNullOrWhiteSpace(patientId))
        {
            filters.Add(Builders<Appointment>.Filter.Eq(appointment => appointment.PatientId, patientId));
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

        if (!string.IsNullOrWhiteSpace(status))
        {
            filters.Add(Builders<Appointment>.Filter.Eq(appointment => appointment.Status, status));
        }

        return filters.Count == 0
            ? Builders<Appointment>.Filter.Empty
            : Builders<Appointment>.Filter.And(filters);
    }
}
