using AstraFlow.Mediator;
using Identity.Application.DTOs.Auth;
using Core.Application.Common;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command for external OAuth provider login.
/// </summary>
public sealed record ExternalLoginCommand(
    string Provider,
    string Token,
    string? DeviceInfo,
    string? IpAddress
) : IRequest<Result<TokenResponse>>;
