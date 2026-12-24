namespace Hms.Api.ViewModels;

public class RoleLoginViewModel
{
    public string Role { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string Subtitle { get; set; } = string.Empty;

    public string Icon { get; set; } = string.Empty;

    public string Accent { get; set; } = string.Empty;

    public string FormAction { get; set; } = string.Empty;

    public string? Email { get; set; }

    public string? ErrorMessage { get; set; }

    public bool ShowRegisterLink { get; set; }
}
