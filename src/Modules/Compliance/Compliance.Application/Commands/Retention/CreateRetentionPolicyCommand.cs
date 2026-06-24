using Core.Application.Abstractions;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Compliance.Application.Commands.Retention;

/// <summary>
/// Command to create retention policy.
/// </summary>
public sealed record CreateRetentionPolicyCommand(
    Guid TenantId,
    string Category,
    string Name,
    string? Description,
    int RetentionDays,
    string ExpiryAction,
    bool IsActive
) : ICommand<Guid>;
