namespace Hms.Api.Dtos;

public class AuthResponse
{
    public string Token { get; set; } = string.Empty;

    public UserSummaryDto User { get; set; } = new();
}
