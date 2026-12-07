using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.Abstractions;

namespace Identity.Application.Queries.Auth;

/// <summary>
/// Resolves the effective <see cref="PasswordPolicyDto"/> for public pre-authentication forms
/// (forgot-password, reset-password, signup) or authenticated password rotation flows.
/// Falls back cleanly to platform policy defaults when tenant hints are absent, invalid, or inactive.
/// </summary>
public sealed record GetPublicPasswordPolicyQuery(
    string? EncryptedTenantId = null,
    string? TenantCode = null
) : IQuery<Result<PasswordPolicyDto>>,
    IPreAuthRlsRequest;
