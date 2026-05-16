using Identity.Application.DTOs.Auth;
using AstraFlow.Mediator;

using Core.Application.Common;
namespace Identity.Application.Commands.Auth;

public record EnableUser2FACommand(Guid UserId) : IRequest<Result<Enable2FAResult>>;
