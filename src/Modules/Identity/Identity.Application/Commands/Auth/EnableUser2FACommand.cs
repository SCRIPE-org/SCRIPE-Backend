using Identity.Application.DTOs.Auth;
using AstraFlow.Mediator;
using Core.Application.Cqrs;

namespace Identity.Application.Commands.Auth;

public record EnableUser2FACommand(Guid UserId) : ICommand<Enable2FAResult>;
