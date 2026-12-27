using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Account;

namespace Identity.Application.Queries.Account;

/// <summary>
/// Searches real operator colleagues strictly inside the caller's tenant boundary
/// (or Platform Sovereign operators when caller is a PlatformUser).
/// </summary>
public sealed record GetAccountColleaguesQuery(string? Search = null, int Limit = 25)
    : IQuery<Result<IReadOnlyList<AccountColleagueOptionDto>>>,
        ISovereignSelfAccountRequest;
