using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.User;

/// <summary>
/// User login command
/// </summary>
public sealed record UserLoginCommand(
    string Username,
    string Password,
    string? DeviceInfo,
    string? IpAddress
) : ICommand<TokenResponse>;
