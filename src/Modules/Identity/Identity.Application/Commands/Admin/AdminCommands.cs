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
) : IRequest<Result>, IWebhookEmitter
{
    public string WebhookEventType => "admin.updated";
}

/// <summary>
/// Delete admin command (soft delete)
/// </summary>
public sealed record DeleteAdminCommand(string Id) : IRequest<Result>, IWebhookEmitter
{
    public string WebhookEventType => "admin.deleted";
}

/// <summary>
/// Activate/deactivate admin command
/// </summary>
public sealed record SetAdminActiveCommand(string Id, bool IsActive) : IRequest<Result>, IWebhookEmitterDynamic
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
) : IRequest<Result>, IWebhookEmitter
{
    public string WebhookEventType => "security.password_changed";
}

/// <summary>
/// Reset admin password (by super admin)
/// </summary>
public sealed record ResetAdminPasswordCommand(string AdminId, string NewPassword)
    : IRequest<Result>,
        IRequireFeature,
        IWebhookEmitter
{
    public string RequiredFeatureName => "Identity.Admins.ResetPassword.Enabled";
    public string WebhookEventType => "security.password_reset_requested";
}
