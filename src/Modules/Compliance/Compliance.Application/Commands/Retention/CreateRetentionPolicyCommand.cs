using Core.Application.Abstractions;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Compliance.Application.Commands.Retention;

public record CreateRetentionPolicyCommand(
    Guid TenantId,
    string Category,
    string Name,
    string? Description,
    int RetentionDays,
    string ExpiryAction,
    bool IsActive
) : IRequest<Result<Guid>>;
