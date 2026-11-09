using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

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
) : ICommand, IWebhookEmitter, IInvalidatesCache, IHasRestrictableFields, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public byte[]? RowVersion { get; set; }

    public string[] CachePrefixesToInvalidate => ["Admin:"];

    public string WebhookEventType => "admin.updated";

    /// <summary>
    /// FLS write-path enforcement resource key -- matches the "admins" key
    /// <c>RestrictedFieldsAuthorizationFilter</c> derives from <c>AdminsController</c>
    /// (lowercased controller name minus the "Controller" suffix; the controller carries no
    /// explicit <c>[Resource]</c> attribute). See
    /// <c>SCRIPE_FieldLevelSecurity_Write_Path_Finding.md</c> §4a.
    /// </summary>
    public string RestrictableResource => "admins";
}

/// <summary>
/// Delete admin command (soft delete)
/// </summary>
public sealed record DeleteAdminCommand(string Id) : ICommand, IWebhookEmitter, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string WebhookEventType => "admin.deleted";
}

/// <summary>
/// Activate/deactivate admin command
/// </summary>
public sealed record SetAdminActiveCommand(string Id, bool IsActive)
    : ICommand,
        IWebhookEmitterDynamic,
        IIdempotentCommand
{
    public byte[]? RowVersion { get; set; }
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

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
) : ICommand, IWebhookEmitter, IIdempotentCommand
{
    public byte[]? RowVersion { get; set; }
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string WebhookEventType => "security.password_changed";
}

/// <summary>
/// Reset admin password (by super admin)
/// </summary>
public sealed record ResetAdminPasswordCommand(string AdminId, string NewPassword)
    : ICommand,
        IRequireFeature,
        IWebhookEmitter,
        IIdempotentCommand
{
    public byte[]? RowVersion { get; set; }
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Identity.Admins.ResetPassword.Enabled";
    public string WebhookEventType => "security.password_reset_requested";
}

/// <summary>
/// Manually complete account setup for an admin who was invited by email (by super admin).
/// Unlike ResetAdminPasswordCommand, MustChangePassword is caller-controlled rather than
/// always forced to true — the admin doing the manual setup decides whether the target
/// must change their password on next login.
/// </summary>
public sealed record ManualSetupAdminCommand(
    string AdminId,
    string NewPassword,
    string ConfirmPassword,
    bool MustChangePassword
) : ICommand, IRequireFeature, IWebhookEmitter, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Identity.Admins.ResetPassword.Enabled";
    public string WebhookEventType => "admin.manual_setup_completed";
}
