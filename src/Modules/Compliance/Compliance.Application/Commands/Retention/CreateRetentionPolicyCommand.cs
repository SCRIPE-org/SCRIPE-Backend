using Core.Application.Abstractions;

namespace Compliance.Application.Commands.Retention;

public record CreateRetentionPolicyCommand(
    Guid TenantId,
    string Category,
    string Name,
    string? Description,
    int RetentionDays,
    string ExpiryAction,
    bool IsActive
) : ICommand<Guid>;
