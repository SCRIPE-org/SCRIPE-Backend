using Core.Application.Abstractions;
using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Compliance.Application.Commands.Retention;

/// <summary>
/// Command payload record used to execute state changes for create retention policy command.
/// Contains fields such as TenantId, Category, Name, Description.
/// </summary>
/// <param name="TenantId">
/// Null creates a global/system-level template (see <see cref="Compliance.Domain.Entities.RetentionPolicy.TenantId"/>).
/// Only reachable by a genuine platform-level caller, since the feature-check pipeline behavior
/// rejects any other no-tenant caller before this handler runs. Otherwise the creating tenant.
/// </param>
/// <summary>
/// Represents the CreateRetentionPolicyCommand type.
/// </summary>
public sealed record CreateRetentionPolicyCommand(
    Guid? TenantId,
    string Category,
    string Name,
    string? Description,
    int RetentionDays,
    string ExpiryAction,
    bool IsActive
) : ICommand<Guid>, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Compliance.Enabled";
}
