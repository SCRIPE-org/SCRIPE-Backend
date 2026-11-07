using Core.Application.Common;
using AstraFlow.Mediator;
using Identity.Application.DTOs.Auth;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Admin login command
/// </summary>
public sealed record AdminLoginCommand(
    string Identifier,
    string Password,
    string? TenantId,
    string? DeviceInfo,
    string? IpAddress,
    /// <summary>
    /// When true, the user explicitly chose the Platform Administration workspace
    /// from the multi-workspace picker. The backend skips CASE B discovery and
    /// authenticates the admin directly against the platform (TenantId = null),
    /// preventing the workspace picker infinite loop.
    /// </summary>
    bool IsPlatformAdmin = false,
    bool StaySignedIn = false
) : ICommand<TokenResponse>, IIdempotentCommand, IContainsSecretsInResponse
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
