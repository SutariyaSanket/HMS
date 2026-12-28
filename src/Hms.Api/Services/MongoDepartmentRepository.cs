using System.Text.RegularExpressions;
using Hms.Api.Models;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Hms.Api.Services;

public class MongoDepartmentRepository : IDepartmentRepository
{
    private readonly IMongoCollection<Department> _departments;

    public MongoDepartmentRepository(IMongoDatabase database)
    {
        _departments = database.GetCollection<Department>(CollectionNames.Departments);
    }

    public Task<Department?> FindByIdAsync(string id)
    {
        if (!ObjectId.TryParse(id, out _))
        {
            return Task.FromResult<Department?>(null);
        }

        return _departments.Find(department => department.Id == id).FirstOrDefaultAsync()!;
    }

    public Task<Department?> FindByNameAsync(string name)
    {
        var pattern = new BsonRegularExpression($"^{Regex.Escape(name.Trim())}$", "i");

        return _departments
            .Find(Builders<Department>.Filter.Regex(department => department.Name, pattern))
            .FirstOrDefaultAsync()!;
    }

    public Task<Department?> FindByCodeAsync(string code)
    {
        return _departments
            .Find(department => department.Code == code)
            .FirstOrDefaultAsync()!;
    }

    public async Task<List<Department>> ListAsync(string? search, int skip, int limit)
    {
        return await _departments
            .Find(BuildFilter(search))
            .SortBy(department => department.Name)
            .Skip(skip)
            .Limit(limit)
            .ToListAsync();
    }

    public Task<long> CountAsync(string? search)
    {
        return _departments.CountDocumentsAsync(BuildFilter(search));
    }

    public Task InsertAsync(Department department)
    {
        return _departments.InsertOneAsync(department);
    }

    public Task UpdateAsync(Department department)
    {
        department.UpdatedAt = DateTime.UtcNow;

        return _departments.ReplaceOneAsync(existing => existing.Id == department.Id, department);
    }

    public async Task<bool> DeleteAsync(string id)
    {
        if (!ObjectId.TryParse(id, out _))
        {
            return false;
        }

        var result = await _departments.DeleteOneAsync(department => department.Id == id);

        return result.DeletedCount > 0;
    }

    private static FilterDefinition<Department> BuildFilter(string? search)
    {
        if (string.IsNullOrWhiteSpace(search))
        {
            return Builders<Department>.Filter.Empty;
        }

        var pattern = new BsonRegularExpression(System.Text.RegularExpressions.Regex.Escape(search.Trim()), "i");

        return Builders<Department>.Filter.Or(
            Builders<Department>.Filter.Regex(department => department.Name, pattern),
            Builders<Department>.Filter.Regex(department => department.Description, pattern),
            Builders<Department>.Filter.Regex(department => department.Code, pattern));
    }
}
