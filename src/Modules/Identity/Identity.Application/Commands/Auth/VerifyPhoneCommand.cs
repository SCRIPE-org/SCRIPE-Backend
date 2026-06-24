using AstraFlow.Mediator;
using Core.Application.Common;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command payload record used to execute state changes for verify phone command.
/// Contains fields such as PhoneNumber.
/// </summary>
public sealed record VerifyPhoneCommand(string PhoneNumber, string Code) : ICommand;
