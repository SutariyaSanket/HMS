using System.Security.Cryptography;
using System.Text;
using Hms.Api.Dtos;
using Hms.Api.Middleware;
using Hms.Api.Models;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Hms.Api.Services;

// Reception verifies identity in person. Only the digest is stored, and a
// single conditional update consumes the proof and preserves the original UHID.
public sealed class PatientLinkService(IMongoDatabase database, UserService users, TimeProvider clock)
{
    private IMongoCollection<Patient> Patients => database.GetCollection<Patient>(CollectionNames.Patients);
    private static string Digest(string code) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(code.Trim())));

    public async Task<object> IssueAsync(string id, VerificationRequest request)
    {
        if (!request.IdentityVerified) throw ApiException.Validation("Verify patient identity in person first.");
        if (!ObjectId.TryParse(id, out _)) throw ApiException.NotFound("Patient not found.");
        var code = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        var expiresAt = clock.GetUtcNow().UtcDateTime.AddMinutes(15);
        var result = await Patients.UpdateOneAsync(x => x.Id == id && x.UserId == null,
            Builders<Patient>.Update.Set(x => x.LinkDigest, Digest(code)).Set(x => x.LinkExpiresAt, expiresAt));
        if (result.MatchedCount != 1) throw ApiException.Conflict("An unlinked patient is required.");
        return new { code, expiresAt };
    }

    public async Task<User> RedeemAsync(RegisterRequest request, DateTime birthDate)
    {
        var digest = Digest(request.RegistrationCode!);
        var phone = request.Phone.Trim();
        var now = clock.GetUtcNow().UtcDateTime;
        var match = Builders<Patient>.Filter.Where(x => x.LinkDigest == digest && x.UserId == null &&
            x.DateOfBirth == birthDate && x.Phone == phone && x.LinkExpiresAt > now);
        var profile = await Patients.Find(match).FirstOrDefaultAsync()
            ?? throw ApiException.Conflict("Verify your details and registration code with reception.");
        var user = await users.CreateAsync(request.Email, request.Password, profile.FullName, Roles.Patient, phone: phone);
        try
        {
            var updated = await Patients.UpdateOneAsync(match & Builders<Patient>.Filter.Eq(x => x.Id, profile.Id),
                Builders<Patient>.Update.Set(x => x.UserId, user.Id).Set(x => x.UpdatedAt, now)
                    .Unset(x => x.LinkDigest).Unset(x => x.LinkExpiresAt));
            if (updated.MatchedCount != 1) throw ApiException.Conflict("Request a new registration code.");
        }
        catch
        {
            if (!await Patients.Find(x => x.UserId == user.Id).AnyAsync()) await users.DeleteAsync(user.Id);
            throw;
        }
        return user;
    }
}
