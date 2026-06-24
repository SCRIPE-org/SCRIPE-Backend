using Core.Application.Caching;
using Core.Application.Abstractions;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Update admin command
/// </summary>
public sealed record UpdateAdminCommand(
    string Id,
    string? FirstName,
    string? LastName,
    string? PhoneNumber,
    string? Email,
    string? Notes,
    bool? IsActive
) : ICommand, IWebhookEmitter, IInvalidatesCache
{
    public byte[]? RowVersion { get; set; }

    public string[] CachePrefixesToInvalidate => ["Admin:"];

    public string WebhookEventType => "admin.updated";
}

/// <summary>
/// Delete admin command (soft delete)
/// </summary>
public sealed record DeleteAdminCommand(string Id) : ICommand, IWebhookEmitter
{
    public string WebhookEventType => "admin.deleted";
}

/// <summary>
/// Activate/deactivate admin command
/// </summary>
public sealed record SetAdminActiveCommand(string Id, bool IsActive) : ICommand, IWebhookEmitterDynamic
{
    public string ResolveWebhookEventType() => IsActive ? "admin.unblocked" : "admin.blocked";
}

/// <summary>
/// Change admin password command
/// </summary>
public sealed record ChangeAdminPasswordCommand(
    string AdminId,
    string CurrentPassword,
    string NewPassword,
    string? TwoFactorCode = null
) : ICommand, IWebhookEmitter
{
    public string WebhookEventType => "security.password_changed";
}

/// <summary>
/// Reset admin password (by super admin)
/// </summary>
public sealed record ResetAdminPasswordCommand(string AdminId, string NewPassword)
    : ICommand,
        IRequireFeature,
        IWebhookEmitter
{
    public string RequiredFeatureName => "Identity.Admins.ResetPassword.Enabled";
    public string WebhookEventType => "security.password_reset_requested";
}
