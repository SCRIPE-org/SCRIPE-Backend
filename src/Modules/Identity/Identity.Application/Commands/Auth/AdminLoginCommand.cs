using Core.Application.Common;
using Core.Application.Messaging;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Admin login command
/// </summary>
public sealed record AdminLoginCommand(
    string Identifier,
    string Password,
    string? TenantId,
    string? DeviceInfo,
    string? IpAddress
) : ICommand<TokenResponse>;
