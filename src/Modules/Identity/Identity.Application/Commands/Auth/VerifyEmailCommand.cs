using AstraFlow.Mediator;
using Core.Application.Common;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command to verify user's email with OTP code.
/// </summary>
public sealed record VerifyEmailCommand(string Email, string Code) : IRequest<Result>;
