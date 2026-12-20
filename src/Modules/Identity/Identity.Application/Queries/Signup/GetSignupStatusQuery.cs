using Core.Application.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Queries.Signup;

/// <summary>
/// Get the current status of a signup session by its Ref.
/// Returns "unknown" for refs that don't match any session (not an error — expired rows are hard-deleted).
/// </summary>
public sealed record GetSignupStatusQuery(string Ref)
    : IQuery<SignupStatusResult>,
        IPreAuthRlsRequest;
