using AstraFlow.Mediator;
using Core.Application.Common;
using Identity.Application.DTOs.Account;

namespace Identity.Application.Queries.Account;

/// <summary>
/// Query for GET /api/v1/account/activity (Page 4: Personal Security &amp; Audit Log).
/// </summary>
/// <param name="Search">Optional case-insensitive filter matching event type or endpoint.</param>
/// <param name="Category">Optional activity category filter (<c>All</c>, <c>Security</c>, <c>Mutation</c>, or <c>Access</c>).</param>
/// <param name="PageSize">Maximum number of entries to retrieve (clamped to 1–100).</param>
public sealed record GetAccountActivityQuery(
    string? Search = null,
    string? Category = null,
    int PageSize = 50
) : IQuery<Result<AccountActivityDto>>;
