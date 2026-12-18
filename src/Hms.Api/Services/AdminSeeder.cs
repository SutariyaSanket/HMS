using Hms.Api.Models;

namespace Hms.Api.Services;

public class AdminSeeder
{
    private readonly UserService _userService;
    private readonly IConfiguration _configuration;
    private readonly ILogger<AdminSeeder> _logger;

    public AdminSeeder(
        UserService userService,
        IConfiguration configuration,
        ILogger<AdminSeeder> logger)
    {
        _userService = userService;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task SeedAsync()
    {
        var email = _configuration["Admin:Email"];
        var password = _configuration["Admin:Password"];

        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            _logger.LogWarning("Admin:Email or Admin:Password is not configured. Skipping admin seed.");
            return;
        }

        if (await _userService.FindByEmailAsync(email) is not null)
        {
            return;
        }

        await _userService.CreateAsync(email, password, "Jignesh Rathod", Roles.Admin);

        _logger.LogInformation("Seeded default admin account.");
    }
}
