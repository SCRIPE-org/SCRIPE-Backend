using Core.Application.Common;
using Identity.Application.DTOs.Auth;
using MediatR;

namespace Identity.Application.Commands.Auth;

public record EnableUser2FACommand(Guid UserId) : IRequest<Result<Enable2FAResult>>;
