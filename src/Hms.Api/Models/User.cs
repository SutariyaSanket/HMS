using MongoDB.Bson.Serialization.Attributes;

namespace Hms.Api.Models;

public class User : BaseDocument
{
    [BsonElement("Email")]
    public string Email { get; set; } = string.Empty;

    [BsonElement("PasswordHash")]
    public string PasswordHash { get; set; } = string.Empty;

    [BsonElement("FullName")]
    public string FullName { get; set; } = string.Empty;

    [BsonElement("Role")]
    public string Role { get; set; } = string.Empty;

    [BsonElement("Phone")]
    public string Phone { get; set; } = string.Empty;

    public int SessionVersion { get; set; }

    [BsonElement("IsActive")]
    public bool IsActive { get; set; } = true;
}
