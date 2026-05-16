using Identity.Application.DTOs.Auth;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Verifies 2FA during login flow for Users. Returns JWT token if successful.
/// </summary>
public record VerifyUser2FACommand(string Username, string Password, string Code) : IRequest<Result<TokenResponse>>;
