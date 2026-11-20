using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Create admin command — supports two modes:
/// 1. Email invitation (default): SendSetupEmail=true, Password is null, Email is required
/// 2. Manual password: SendSetupEmail=false, Password is required, optional MustChangePassword flag
/// </summary>
public sealed record CreateAdminCommand(
    string Username,
    string? Password,
    string? FirstName,
    string? LastName,
    string? PhoneNumber,
    string? Email,
    string? Notes,
    List<string>? RoleIds,
    List<string>? UserGroupIds,
    Guid? TenantId = null,
    bool SendSetupEmail = true,
    bool MustChangePassword = false
) : ICommand<string>, IRequireFeature, IWebhookEmitter, IInvalidatesCache, IIdempotentCommand
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when an administrator is created.</summary>
    public string[] CachePrefixesToInvalidate => ["Admin:", "UserGroup:"];

    /// <summary>Gets the required feature gate name.</summary>
    public string RequiredFeatureName => "Identity.Admins.Enabled";

    /// <summary>Gets the webhook event type emitted by this command.</summary>
    public string WebhookEventType => "admin.created";
}
