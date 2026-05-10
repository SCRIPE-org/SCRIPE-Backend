using AstraFlow.Mediator;
using Core.Application.Cqrs;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command to verify user's email with OTP code.
/// </summary>
public sealed record VerifyEmailCommand(string Email, string Code) : ICommand;
