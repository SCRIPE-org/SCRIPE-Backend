using Core.Application.Abstractions;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Compliance.Application.Commands.Retention;

public sealed record CreateRetentionPolicyCommand(
    Guid TenantId,
    string Category,
    string Name,
    string? Description,
    int RetentionDays,
    string ExpiryAction,
    bool IsActive
) : ICommand<Guid>;
