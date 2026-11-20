using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.DTOs.RecycleBin;

namespace Identity.Application.Queries.RecycleBin;

/// <summary>
/// Query to get all soft-deleted items in the recycle bin
/// </summary>
public sealed record GetDeletedItemsQuery : IQuery<Result<DeletedItemsResponse>>;
