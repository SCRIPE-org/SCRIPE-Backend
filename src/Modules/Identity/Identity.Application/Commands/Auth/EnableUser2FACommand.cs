using Identity.Application.DTOs.Auth;
using AstraFlow.Mediator;

using Core.Application.Common;
namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command to enable user2 f a.
/// </summary>
public sealed record EnableUser2FACommand(Guid UserId) : ICommand<Enable2FAResult>;
