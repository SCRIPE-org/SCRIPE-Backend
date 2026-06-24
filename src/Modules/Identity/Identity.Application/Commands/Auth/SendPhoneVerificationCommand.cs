using AstraFlow.Mediator;
using Identity.Application.DTOs.Auth;
using Core.Application.Common;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command payload record used to execute state changes for send phone verification command.
/// Contains fields such as PhoneNumber.
/// </summary>
public sealed record SendPhoneVerificationCommand(string PhoneNumber) : ICommand<OtpSendResponse>;
