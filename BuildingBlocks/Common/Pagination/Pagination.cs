namespace EduCare.BuildingBlocks.Application.Pagination;

/// <summary>
/// Enforces bounded pagination across all list endpoints (NFR-PERF-004).
/// Unbounded queries are rejected or strictly clamped to MaxPageSize.
/// </summary>
public sealed record PageRequest
{
    public const int DefaultPageSize = 25;
    public const int MaxPageSize = 100;

    public int Page { get; }
    public int PageSize { get; }
    public int Skip => checked((Page - 1) * PageSize);

    public PageRequest(int page = 1, int pageSize = DefaultPageSize)
    {
        if (page < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(page), "Page number must be at least 1.");
        }

        if (pageSize < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(pageSize), "Page size must be at least 1.");
        }

        if (pageSize > MaxPageSize)
        {
            throw new ArgumentOutOfRangeException(
                nameof(pageSize),
                $"Page size cannot exceed {MaxPageSize} items to prevent unbounded queries.");
        }

        Page = page;
        PageSize = pageSize;
    }

    public static PageRequest CreateClamped(int? page, int? pageSize)
    {
        int safePage = page is null or < 1 ? 1 : page.Value;
        int safeSize = pageSize is null or < 1
            ? DefaultPageSize
            : Math.Min(pageSize.Value, MaxPageSize);

        return new PageRequest(safePage, safeSize);
    }
}

public sealed record PagedResponse<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    long TotalCount)
{
    public int TotalPages => TotalCount == 0 ? 0 : (int)Math.Ceiling((double)TotalCount / PageSize);
    public bool HasPreviousPage => Page > 1;
    public bool HasNextPage => Page < TotalPages;
}
