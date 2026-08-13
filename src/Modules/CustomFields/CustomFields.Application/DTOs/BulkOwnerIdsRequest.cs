namespace CustomFields.Application.DTOs;

/// <summary>
/// Body for the bulk values read. POST, not GET-with-query-string, because a
/// full table page's worth of encrypted owner ids can exceed comfortable URL
/// length limits -- same reasoning as every other "search/bulk-fetch with a
/// caller-supplied id list" endpoint convention in this codebase.
/// </summary>
public sealed record BulkOwnerIdsRequest(
    IReadOnlyList<string>? OwnerIds
);
