namespace Compliance.Application.Queries.DataInventory;

public record GetDataInventoryQuery(
    int Page,
    int PageSize,
    string? Search
) : IQuery<object>;
