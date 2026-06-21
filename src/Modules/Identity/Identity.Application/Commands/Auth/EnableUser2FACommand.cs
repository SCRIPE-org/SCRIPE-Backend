using Identity.Application.DTOs.Auth;
using AstraFlow.Mediator;

using Core.Application.Common;
namespace Identity.Application.Commands.Auth;

public sealed record EnableUser2FACommand(Guid UserId) : ICommand<Enable2FAResult>;
