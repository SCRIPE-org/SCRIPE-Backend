using Core.Application.Common;
using Core.Application.Idempotency;

namespace Plugins.Application.Commands.GrantPluginPermission;

/// <summary>Command to grant a specific platform permission to a plugin installation on behalf of a tenant admin.</summary>
/// <summary>
/// Represents the GrantPluginPermissionCommand type.
/// </summary>
public sealed record GrantPluginPermissionCommand(
    Guid InstallationId,
    Guid TenantId,
    Guid GrantedByUserId,
    string Permission
) : ICommand, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Plugins.Enabled";
}
