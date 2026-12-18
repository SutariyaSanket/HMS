namespace Hms.Api.Dtos;

public class ErrorResponse
{
    public string Type { get; set; } = "about:blank";

    public string Title { get; set; } = string.Empty;

    public int Status { get; set; }

    public string Detail { get; set; } = string.Empty;

    public string Error { get; set; } = string.Empty;

    public string Code { get; set; } = string.Empty;
}
