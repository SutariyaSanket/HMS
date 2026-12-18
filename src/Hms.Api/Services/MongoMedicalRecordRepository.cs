using Hms.Api.Models;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Hms.Api.Services;

public class MongoMedicalRecordRepository : IMedicalRecordRepository
{
    private readonly IMongoCollection<MedicalRecord> _records;

    public MongoMedicalRecordRepository(IMongoDatabase database)
    {
        _records = database.GetCollection<MedicalRecord>(CollectionNames.MedicalRecords);
    }

    public Task<MedicalRecord?> FindByIdAsync(string id)
    {
        if (!ObjectId.TryParse(id, out _))
        {
            return Task.FromResult<MedicalRecord?>(null);
        }

        return _records.Find(record => record.Id == id).FirstOrDefaultAsync()!;
    }

    public async Task<List<MedicalRecord>> ListByPatientAsync(string patientId, int skip, int limit)
    {
        return await _records
            .Find(record => record.PatientId == patientId)
            .SortByDescending(record => record.VisitDate)
            .ThenByDescending(record => record.CreatedAt)
            .Skip(skip)
            .Limit(limit)
            .ToListAsync();
    }

    public Task<long> CountByPatientAsync(string patientId)
    {
        return _records.CountDocumentsAsync(record => record.PatientId == patientId);
    }

    public async Task<bool> ExistsByAppointmentIdAsync(string appointmentId)
    {
        var count = await _records.CountDocumentsAsync(
            record => record.AppointmentId == appointmentId,
            new CountOptions { Limit = 1 });

        return count > 0;
    }

    public Task InsertAsync(MedicalRecord record)
    {
        return _records.InsertOneAsync(record);
    }
}
