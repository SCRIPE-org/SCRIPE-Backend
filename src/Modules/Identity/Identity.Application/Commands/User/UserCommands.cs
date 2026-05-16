using Core.Application.Abstractions;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Identity.Application.Commands.User;

/// <summary>
/// Command to update user profile
/// </summary>
public record UpdateUserCommand(
    string Id,
    string? FirstName,
    string? LastName,
    string? MiddleName,
    DateTime? BirthDate,
    int? Gender,
    string? Country,
    string? Government,
    string? City,
    string? Notes
) : IRequest<Result>, IWebhookEmitter
{
    public string WebhookEventType => "user.updated";
}

/// <summary>
/// Command to delete user (soft delete)
/// </summary>
public record DeleteUserCommand(string Id) : IRequest<Result>, IWebhookEmitter
{
    public string WebhookEventType => "user.deleted";
}

/// <summary>
/// Command to activate/deactivate user
/// </summary>
public record SetUserActiveCommand(string Id, bool IsActive) : IRequest<Result>, IWebhookEmitterDynamic
{
    public string ResolveWebhookEventType() => IsActive ? "user.unblocked" : "user.blocked";
}

/// <summary>
/// Command to unlock a locked user account
/// </summary>
public record UnlockUserCommand(string Id) : IRequest<Result>, IRequireFeature
{
    public string RequiredFeatureName => "Identity.Users.Unlock.Enabled";
}
