using Core.Application.Common;
using Core.Application.Idempotency;

namespace Plugins.Application.Commands.UpgradePlugin;

/// <summary>
/// Command payload record used to execute state changes for rollback plugin installation command.
/// Contains fields such as InstallationId, TenantId, PreviousVersionId.
/// </summary>
public sealed record RollbackPluginInstallationCommand(
    Guid InstallationId,
    Guid TenantId,
    Guid PreviousVersionId
) : ICommand, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Plugins.Enabled";
}
