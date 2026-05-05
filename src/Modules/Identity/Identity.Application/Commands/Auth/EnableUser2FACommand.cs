using Identity.Application.DTOs.Auth;
using Core.Application.Messaging;

namespace Identity.Application.Commands.Auth;

public record EnableUser2FACommand(Guid UserId) : ICommand<Enable2FAResult>;
