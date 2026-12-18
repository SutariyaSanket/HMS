using Hms.Api.Models;
using MongoDB.Driver;

namespace Hms.Api.Services;

public class MongoPrescriptionRepository : IPrescriptionRepository
{
    private readonly IMongoCollection<Prescription> _prescriptions;

    public MongoPrescriptionRepository(IMongoDatabase database)
    {
        _prescriptions = database.GetCollection<Prescription>(CollectionNames.Prescriptions);
    }

    public async Task<List<Prescription>> ListByPatientAsync(string patientId, int skip, int limit)
    {
        return await _prescriptions
            .Find(prescription => prescription.PatientId == patientId)
            .SortByDescending(prescription => prescription.CreatedAt)
            .Skip(skip)
            .Limit(limit)
            .ToListAsync();
    }

    public Task<long> CountByPatientAsync(string patientId)
    {
        return _prescriptions.CountDocumentsAsync(
            prescription => prescription.PatientId == patientId);
    }

    public Task InsertAsync(Prescription prescription)
    {
        return _prescriptions.InsertOneAsync(prescription);
    }
}
