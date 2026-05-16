using AstraFlow.Mediator;
using Core.Application.Common;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command to verify user's phone with OTP code.
/// </summary>
public sealed record VerifyPhoneCommand(string PhoneNumber, string Code) : IRequest<Result>;
