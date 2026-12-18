using Hms.Api.Models;

namespace Hms.Api.Services;

public interface IJwtTokenService
{
    string CreateToken(User user);
}
