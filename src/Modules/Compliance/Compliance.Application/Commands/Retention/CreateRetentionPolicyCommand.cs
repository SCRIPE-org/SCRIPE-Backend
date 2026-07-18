using Core.Application.Abstractions;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Compliance.Application.Commands.Retention;

/// <summary>
/// Command payload record used to execute state changes for create retention policy command.
/// Contains fields such as TenantId, Category, Name, Description.
/// </summary>
public sealed record CreateRetentionPolicyCommand(
    Guid TenantId,
    string Category,
    string Name,
    string? Description,
    int RetentionDays,
    string ExpiryAction,
    bool IsActive
) : ICommand<Guid>, IRequireFeature
{
    public string RequiredFeatureName => "Compliance.Enabled";
}
