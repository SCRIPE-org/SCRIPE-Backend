namespace Core.Application.Common;

/// <summary>
/// Paginated result wrapper for list responses
/// </summary>
/// <typeparam name="T">The type of items in the result</typeparam>
/// <summary>
/// Represents the PagedResult type.
/// </summary>
public sealed class PagedResult<T>
{
    public IReadOnlyList<T> Items { get; }
    public int TotalCount { get; }
    public int PageNumber { get; }
    public int PageSize { get; }
    public int TotalPages => (int)Math.Ceiling(TotalCount / (double)PageSize);
    public bool HasPreviousPage => PageNumber > 1;
    public bool HasNextPage => PageNumber < TotalPages;

    /// <summary>Indicates a bounded result may omit additional matches.</summary>
    [System.Text.Json.Serialization.JsonIgnore(
        Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault
    )]
    public bool MayHaveMoreResults { get; }

    /// <summary>
    /// Maximum allowed page size to prevent DoS via excessive queries.
    /// </summary>
    public const int MaxPageSize = 100;

    public PagedResult(
        IReadOnlyList<T> items,
        int totalCount,
        int pageNumber,
        int pageSize,
        bool mayHaveMoreResults = false
    )
    {
        Items = items;
        TotalCount = totalCount;
        PageNumber = Math.Max(1, pageNumber);
        MayHaveMoreResults = mayHaveMoreResults;
        // S0.18: Enforce maximum page size
        PageSize = Math.Clamp(pageSize, 1, MaxPageSize);
    }

    /// <summary>
    /// Create an empty paged result
    /// </summary>
    public static PagedResult<T> Empty(int pageNumber = 1, int pageSize = 10) =>
        new([], 0, pageNumber, pageSize);

    /// <summary>
    /// Map items to a different type
    /// </summary>
    public PagedResult<TDestination> Map<TDestination>(Func<T, TDestination> mapper) =>
        new(Items.Select(mapper).ToList(), TotalCount, PageNumber, PageSize, MayHaveMoreResults);
}
