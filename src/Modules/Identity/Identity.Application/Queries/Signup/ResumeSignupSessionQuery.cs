using Core.Application.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Queries.Signup;

/// <summary>
/// Validate and return the plan snapshot for a pending/awaiting-payment session.
/// Returns null for unknown refs, terminal states, or hard-deleted sessions.
/// Rate-limited on the same "signup-status" policy as GET /status.
/// </summary>
public sealed record ResumeSignupSessionQuery(string SignupRef)
    : IQuery<ResumeSessionResult?>,
        IPreAuthRlsRequest;
