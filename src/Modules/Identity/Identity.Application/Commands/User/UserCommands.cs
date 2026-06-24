using Core.Application.Caching;
using Core.Application.Abstractions;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Identity.Application.Commands.User;

/// <summary>
/// Command to update user profile
/// </summary>
public sealed record UpdateUserCommand(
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
) : ICommand, IWebhookEmitter, IInvalidatesCache
{
    public byte[]? RowVersion { get; set; }

    public string[] CachePrefixesToInvalidate => ["User:"];

    public string WebhookEventType => "user.updated";
}

/// <summary>
/// Command to delete user (soft delete)
/// </summary>
public sealed record DeleteUserCommand(string Id) : ICommand, IWebhookEmitter
{
    public string WebhookEventType => "user.deleted";
}

/// <summary>
/// Command to activate/deactivate user
/// </summary>
public sealed record SetUserActiveCommand(string Id, bool IsActive) : ICommand, IWebhookEmitterDynamic
{
    public string ResolveWebhookEventType() => IsActive ? "user.unblocked" : "user.blocked";
}

/// <summary>
/// Command to unlock a locked user account
/// </summary>
public sealed record UnlockUserCommand(string Id) : ICommand, IRequireFeature
{
    public string RequiredFeatureName => "Identity.Users.Unlock.Enabled";
}
