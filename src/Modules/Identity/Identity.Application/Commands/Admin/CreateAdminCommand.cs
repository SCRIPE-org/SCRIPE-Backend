using Core.Application.Abstractions;
using AstraFlow.Mediator;
using Core.Application.Common;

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
) : IRequest<Result<string>>, IRequireFeature, IWebhookEmitter
{
    public string RequiredFeatureName => "Identity.Admins.Enabled";
    public string WebhookEventType => "admin.created";
}
