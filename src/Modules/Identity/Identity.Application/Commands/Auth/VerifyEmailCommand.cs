using AstraFlow.Mediator;
using Core.Application.Common;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command payload record used to execute state changes for verify email command.
/// Contains fields such as Email.
/// </summary>
public sealed record VerifyEmailCommand(string Email, string Code) : ICommand;
