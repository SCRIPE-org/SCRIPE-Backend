using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Queries.Auth;

/// <summary>
/// Queries the caller's session-bound Sudo step-up elevation state, available verification factors,
/// and mandatory factor policy.
/// </summary>
public sealed record GetSudoStatusQuery : IQuery<Result<SudoStatusDto>>;
