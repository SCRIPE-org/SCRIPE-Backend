using Identity.Application.Abstractions;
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
/// <param name="Page">1-based page index (minimum 1).</param>
/// <param name="FromUtc">Optional inclusive UTC start timestamp filter.</param>
/// <param name="ToUtc">Optional inclusive UTC end timestamp filter.</param>
/// <param name="Outcome">Optional outcome filter (<c>ALL</c>, <c>SUCCESS</c>, or <c>FAILURE</c>).</param>
public sealed record GetAccountActivityQuery(
    string? Search = null,
    string? Category = null,
    int PageSize = 50,
    int Page = 1,
    DateTime? FromUtc = null,
    DateTime? ToUtc = null,
    string? Outcome = null
) : IQuery<Result<AccountActivityDto>>,
    ISovereignSelfAccountRequest;
