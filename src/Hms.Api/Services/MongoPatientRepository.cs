using Hms.Api.Models;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Hms.Api.Services;

public class MongoPatientRepository : IPatientRepository
{
    private readonly IMongoCollection<Patient> _patients;
    private readonly IMongoCollection<Appointment> _visits;

    public MongoPatientRepository(IMongoDatabase database)
    {
        _patients = database.GetCollection<Patient>(CollectionNames.Patients);
        _visits = database.GetCollection<Appointment>(CollectionNames.Appointments);
    }

    public Task<Patient?> FindByIdAsync(string id)
    {
        if (!ObjectId.TryParse(id, out _))
        {
            return Task.FromResult<Patient?>(null);
        }

        return _patients.Find(patient => patient.Id == id).FirstOrDefaultAsync()!;
    }

    public Task<Patient?> FindByUserIdAsync(string userId)
    {
        return _patients.Find(patient => patient.UserId == userId).FirstOrDefaultAsync()!;
    }

    public Task<Patient?> FindByPhoneAsync(string phone)
    {
        return _patients.Find(patient => patient.Phone == phone).FirstOrDefaultAsync()!;
    }

    public Task<Patient?> FindByUhidAsync(string uhid)
    {
        return _patients.Find(patient => patient.UHID == uhid).FirstOrDefaultAsync()!;
    }

    public async Task<List<Patient>> ListAsync(string? search, int skip, int limit)
    {
        return await _patients
            .Find(BuildFilter(search))
            .SortBy(patient => patient.CreatedAt)
            .Skip(skip)
            .Limit(limit)
            .ToListAsync();
    }

    public Task<long> CountAsync(string? search)
    {
        return _patients.CountDocumentsAsync(BuildFilter(search));
    }

    public Task<bool> PossibleDuplicateAsync(string phone, DateTime birthDate) =>
        _patients.Find(x => x.Phone == phone && x.DateOfBirth == birthDate).AnyAsync();

    public async Task<(List<Patient> Items, long Total)> AssignedAsync(string doctorId, string? search, int skip, int limit)
    {
        var ids = await _visits.Distinct(x => x.PatientId, x => x.DoctorId == doctorId &&
            (x.Status == AppointmentStatuses.Scheduled || x.Status == AppointmentStatuses.CheckedIn ||
             x.Status == AppointmentStatuses.InConsultation || x.Status == AppointmentStatuses.Completed)).ToListAsync();
        var filter = BuildFilter(search) & Builders<Patient>.Filter.In(x => x.Id, ids);
        var page = await _patients.Find(filter).SortBy(x => x.Id).Skip(skip).Limit(limit).ToListAsync();
        return (page, await _patients.CountDocumentsAsync(filter));
    }

    public Task InsertAsync(Patient patient)
    {
        return _patients.InsertOneAsync(patient);
    }

    public Task UpdateAsync(Patient patient)
    {
        patient.UpdatedAt = DateTime.UtcNow;

        return _patients.ReplaceOneAsync(existing => existing.Id == patient.Id, patient);
    }

    public async Task<bool> DeleteAsync(string id)
    {
        if (!ObjectId.TryParse(id, out _))
        {
            return false;
        }

        var result = await _patients.DeleteOneAsync(patient => patient.Id == id);

        return result.DeletedCount > 0;
    }

    private static FilterDefinition<Patient> BuildFilter(string? search)
    {
        if (string.IsNullOrWhiteSpace(search))
        {
            return Builders<Patient>.Filter.Empty;
        }

        var pattern = new BsonRegularExpression(System.Text.RegularExpressions.Regex.Escape(search.Trim()), "i");

        if (ObjectId.TryParse(search.Trim(), out _))
            return Builders<Patient>.Filter.Eq(patient => patient.Id, search.Trim());
        return Builders<Patient>.Filter.Or(
            Builders<Patient>.Filter.Regex(patient => patient.FullName, pattern),
            Builders<Patient>.Filter.Regex(patient => patient.Phone, pattern),
            Builders<Patient>.Filter.Regex(patient => patient.UHID, pattern));
    }
}
