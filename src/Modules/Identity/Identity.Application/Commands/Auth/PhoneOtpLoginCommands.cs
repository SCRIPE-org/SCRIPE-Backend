using Core.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Request a phone OTP for login.
/// Resolves the admin by identifier, sends a 6-digit code to their registered phone.
/// Always returns success (enumeration-safe — never reveals if phone/account exists).
/// </summary>
public sealed record RequestPhoneOtpLoginCommand(
    /// <summary>Email or username to resolve the admin</summary>
    string Identifier,
    /// <summary>Optional tenant scope for multi-tenant disambiguation</summary>
    string? TenantId
) : ICommand<PhoneOtpRequestResponse>, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>
/// Verify a phone OTP and issue JWT tokens on success.
/// Performs all standard login checks (active, activated, lockout, tenant status).
/// </summary>
public sealed record VerifyPhoneOtpLoginCommand(
    string Identifier,
    string Code,
    string? TenantId,
    string? DeviceInfo,
    string? IpAddress
) : ICommand<TokenResponse>, IIdempotentCommand, IContainsSecretsInResponse
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
