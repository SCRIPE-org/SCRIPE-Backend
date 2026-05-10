using AstraFlow.Mediator;
using Core.Application.Cqrs;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command to verify user's phone with OTP code.
/// </summary>
public sealed record VerifyPhoneCommand(string PhoneNumber, string Code) : ICommand;
