using Hms.Api.Models;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Hms.Api.Services;

public class MongoDoctorRepository : IDoctorRepository
{
    private readonly IMongoCollection<Doctor> _doctors;

    public MongoDoctorRepository(IMongoDatabase database)
    {
        _doctors = database.GetCollection<Doctor>(CollectionNames.Doctors);
    }

    public Task<Doctor?> FindByIdAsync(string id)
    {
        if (!ObjectId.TryParse(id, out _))
        {
            return Task.FromResult<Doctor?>(null);
        }

        return _doctors.Find(doctor => doctor.Id == id).FirstOrDefaultAsync()!;
    }

    public Task<Doctor?> FindByUserIdAsync(string userId)
    {
        return _doctors.Find(doctor => doctor.UserId == userId).FirstOrDefaultAsync()!;
    }

    public Task<Doctor?> FindByRegistrationNoAsync(string registrationNo)
    {
        return _doctors.Find(doctor => doctor.RegistrationNo == registrationNo).FirstOrDefaultAsync()!;
    }

    public Task<Doctor?> FindByDepartmentCodeAsync(string departmentCode)
    {
        return _doctors
            .Find(doctor => doctor.DepartmentCode == departmentCode && doctor.IsActive)
            .FirstOrDefaultAsync()!;
    }

    public async Task<List<Doctor>> ListAsync(
        string? departmentId,
        string? search,
        int skip,
        int limit)
    {
        return await _doctors
            .Find(BuildFilter(departmentId, search))
            .SortBy(doctor => doctor.CreatedAt)
            .Skip(skip)
            .Limit(limit)
            .ToListAsync();
    }

    public Task<long> CountAsync(string? departmentId, string? search)
    {
        return _doctors.CountDocumentsAsync(BuildFilter(departmentId, search));
    }

    public Task<long> CountByDepartmentAsync(string departmentId)
    {
        return _doctors.CountDocumentsAsync(doctor => doctor.DepartmentId == departmentId);
    }

    public Task InsertAsync(Doctor doctor)
    {
        return _doctors.InsertOneAsync(doctor);
    }

    public Task UpdateAsync(Doctor doctor)
    {
        doctor.UpdatedAt = DateTime.UtcNow;

        return _doctors.ReplaceOneAsync(existing => existing.Id == doctor.Id, doctor);
    }

    private static FilterDefinition<Doctor> BuildFilter(string? departmentId, string? search)
    {
        var filters = new List<FilterDefinition<Doctor>>();

        if (!string.IsNullOrWhiteSpace(departmentId))
        {
            filters.Add(Builders<Doctor>.Filter.Eq(doctor => doctor.DepartmentId, departmentId));
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = new BsonRegularExpression(System.Text.RegularExpressions.Regex.Escape(search.Trim()), "i");
            filters.Add(Builders<Doctor>.Filter.Or(
                Builders<Doctor>.Filter.Regex(doctor => doctor.Specialization, pattern),
                Builders<Doctor>.Filter.Regex(doctor => doctor.Qualification, pattern),
                Builders<Doctor>.Filter.Regex(doctor => doctor.FullName, pattern),
                Builders<Doctor>.Filter.Regex(doctor => doctor.RegistrationNo, pattern)));
        }

        return filters.Count == 0
            ? Builders<Doctor>.Filter.Empty
            : Builders<Doctor>.Filter.And(filters);
    }
}
