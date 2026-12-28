using Hms.Api.Models;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Hms.Api.Services;

public class MongoUserRepository : IUserRepository
{
    private readonly IMongoCollection<User> _users;

    public MongoUserRepository(IMongoDatabase database)
    {
        _users = database.GetCollection<User>(CollectionNames.Users);
    }

    public Task<User?> FindByIdAsync(string id)
    {
        if (!ObjectId.TryParse(id, out _))
        {
            return Task.FromResult<User?>(null);
        }

        return _users.Find(user => user.Id == id).FirstOrDefaultAsync()!;
    }

    public Task<User?> FindByEmailAsync(string email)
    {
        return _users.Find(user => user.Email == email).FirstOrDefaultAsync()!;
    }

    public async Task<List<User>> ListAsync(string? search, int skip, int limit)
    {
        return await _users
            .Find(BuildFilter(search))
            .SortBy(user => user.CreatedAt)
            .Skip(skip)
            .Limit(limit)
            .ToListAsync();
    }

    public Task<long> CountAsync(string? search)
    {
        return _users.CountDocumentsAsync(BuildFilter(search));
    }

    public Task<long> CountActiveAdminsAsync() =>
        _users.CountDocumentsAsync(u => u.Role == Roles.Admin && u.IsActive);

    public Task InsertAsync(User user)
    {
        return _users.InsertOneAsync(user);
    }

    public Task UpdateAsync(User user)
    {
        user.UpdatedAt = DateTime.UtcNow;

        return _users.ReplaceOneAsync(existing => existing.Id == user.Id, user);
    }

    public async Task<bool> DeleteAsync(string id)
    {
        if (!ObjectId.TryParse(id, out _))
        {
            return false;
        }

        var result = await _users.DeleteOneAsync(user => user.Id == id);

        return result.DeletedCount > 0;
    }

    private static FilterDefinition<User> BuildFilter(string? search)
    {
        if (string.IsNullOrWhiteSpace(search))
        {
            return Builders<User>.Filter.Empty;
        }

        var pattern = new BsonRegularExpression(System.Text.RegularExpressions.Regex.Escape(search.Trim()), "i");

        return Builders<User>.Filter.Or(
            Builders<User>.Filter.Regex(user => user.Email, pattern),
            Builders<User>.Filter.Regex(user => user.FullName, pattern));
    }
}
