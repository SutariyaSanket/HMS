namespace Hms.Api.ViewModels;

public class RoleLoginViewModel
{
    public string Title { get; set; } = string.Empty;

    public string Subtitle { get; set; } = string.Empty;

    public string ActiveTab { get; set; } = string.Empty;

    public bool ShowTabs { get; set; }

    public string FormAction { get; set; } = string.Empty;

    public string? Email { get; set; }

    public string? ErrorMessage { get; set; }

    public bool ShowRegisterLink { get; set; }
}
