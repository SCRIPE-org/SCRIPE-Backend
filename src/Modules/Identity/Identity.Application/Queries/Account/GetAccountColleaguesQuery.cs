using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Account;

namespace Identity.Application.Queries.Account;

/// <summary>
/// Searches real administrator colleagues strictly inside the caller's tenant boundary
/// (or Platform Sovereign administrators when caller is a PlatformAdmin).
/// </summary>
public sealed record GetAccountColleaguesQuery(string? Search = null, int Limit = 25)
    : IQuery<Result<IReadOnlyList<AccountColleagueOptionDto>>>,
        ISovereignSelfAccountRequest;
