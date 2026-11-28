namespace PavementVisionAI.ViewModels;

public class PaginationViewModel
{
    public const int DefaultPageSize = 10;

    public int CurrentPage { get; set; } = 1;
    public int PageSize { get; set; } = DefaultPageSize;
    public int TotalItems { get; set; }
    public int TotalPages => TotalItems == 0 ? 1 : (int)Math.Ceiling(TotalItems / (double)PageSize);
    public bool HasPreviousPage => CurrentPage > 1;
    public bool HasNextPage => CurrentPage < TotalPages;

    public string Action { get; set; } = "Index";
    public string Controller { get; set; } = string.Empty;
    public Dictionary<string, string?> RouteValues { get; set; } = new();

    public static (int Page, int PageSize) NormalizePage(int page, int totalItems, int pageSize = DefaultPageSize)
    {
        int safeSize = Math.Clamp(pageSize, 1, 100);
        int totalPages = totalItems == 0 ? 1 : (int)Math.Ceiling(totalItems / (double)safeSize);
        int safePage = Math.Clamp(page, 1, totalPages);
        return (safePage, safeSize);
    }
}
