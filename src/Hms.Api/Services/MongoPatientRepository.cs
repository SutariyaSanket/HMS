using Hms.Api.Models;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Hms.Api.Services;

public class MongoPatientRepository : IPatientRepository
{
    private readonly IMongoCollection<Patient> _patients;

    public MongoPatientRepository(IMongoDatabase database)
    {
        _patients = database.GetCollection<Patient>(CollectionNames.Patients);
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

        var pattern = new BsonRegularExpression(search.Trim(), "i");

        return Builders<Patient>.Filter.Or(
            Builders<Patient>.Filter.Regex(patient => patient.FullName, pattern),
            Builders<Patient>.Filter.Regex(patient => patient.Phone, pattern),
            Builders<Patient>.Filter.Regex(patient => patient.UHID, pattern));
    }
}
