using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.User;

/// <summary>
/// Command payload record used to execute state changes for update user command.
/// Contains fields such as Id, FirstName, LastName, MiddleName.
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
) : ICommand, IWebhookEmitter, IInvalidatesCache, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public byte[]? RowVersion { get; set; }

    public string[] CachePrefixesToInvalidate => ["User:"];

    public string WebhookEventType => "user.updated";
}

/// <summary>
/// Command payload record used to execute state changes for delete user command.
/// Contains fields such as Id, WebhookEventType, Id, ResolveWebhookEventType.
/// </summary>
public sealed record DeleteUserCommand(string Id) : ICommand, IWebhookEmitter, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string WebhookEventType => "user.deleted";
}

/// <summary>
/// Command payload record used to execute state changes for set user active command.
/// Contains fields such as Id, ResolveWebhookEventType, Id, RequiredFeatureName.
/// </summary>
public sealed record SetUserActiveCommand(string Id, bool IsActive)
    : ICommand,
        IWebhookEmitterDynamic,
        IIdempotentCommand
{
    public byte[]? RowVersion { get; set; }
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    public string ResolveWebhookEventType() => IsActive ? "user.unblocked" : "user.blocked";
}

/// <summary>
/// Command payload record used to execute state changes for unlock user command.
/// Contains fields such as Id, RequiredFeatureName.
/// </summary>
public sealed record UnlockUserCommand(string Id) : ICommand, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Identity.Users.Unlock.Enabled";
}
