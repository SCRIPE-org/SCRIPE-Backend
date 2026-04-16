using Core.Application.Abstractions;
using Core.Application.Messaging;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Create admin command
/// RoleIds is required - admin must be assigned to at least one role at creation
/// </summary>
public sealed record CreateAdminCommand(
    string Username,
    string Password,
    string? FirstName,
    string? LastName,
    string? PhoneNumber,
    string? Email,
    string? Notes,
    List<string>? RoleIds,
    List<string>? UserGroupIds,
    Guid? TenantId = null
) : ICommand<string>, IRequireFeature, IWebhookEmitter
{
    public string RequiredFeatureName => "Identity.Admins.Enabled";
    public string WebhookEventType => "admin.created";
}
