namespace Core.Application.Common;

/// <summary>
/// Canonical pagination clamping helpers enforcing bounded queries across controllers
/// and repositories (<c>page &gt;= 1</c>, <c>1 &lt;= pageSize &lt;= MaxPageSize</c>).
/// </summary>
public static class PaginationBounds
{
    /// <summary>Default 1-based page index.</summary>
    public const int DefaultPage = 1;

    /// <summary>Default page size when a caller supplies a non-positive value.</summary>
    public const int DefaultPageSize = 20;

    /// <summary>Hard upper bound enforced on paginated list requests.</summary>
    public const int MaxPageSize = 100;

    /// <summary>Clamps <paramref name="page"/> to at least 1.</summary>
    public static int NormalizePage(int page) => page < 1 ? DefaultPage : page;

    /// <summary>
    /// Clamps <paramref name="pageSize"/> to <c>[1, maxPageSize]</c>.
    /// </summary>
    public static int NormalizePageSize(int pageSize, int maxPageSize = MaxPageSize)
    {
        var ceiling = maxPageSize < 1 ? MaxPageSize : maxPageSize;
        return Math.Clamp(pageSize, 1, ceiling);
    }

    /// <summary>
    /// Normalizes both <paramref name="page"/> and <paramref name="pageSize"/> in place.
    /// </summary>
    public static void Normalize(ref int page, ref int pageSize, int maxPageSize = MaxPageSize)
    {
        page = NormalizePage(page);
        pageSize = NormalizePageSize(pageSize, maxPageSize);
    }
}
