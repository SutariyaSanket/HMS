namespace Hms.Api.Dtos;

public static class Paging
{
    public const int MaxPageSize = 50;

    public static int NormalizePage(int page) => Math.Max(page, 1);

    public static int NormalizePageSize(int pageSize) =>
        Math.Clamp(pageSize, 1, MaxPageSize);
}
