namespace Compliance.Application.Commands.Retention;

public record UpdateRetentionPolicyCommand(
    Guid TenantId,
    Guid PolicyId,
    int RetentionDays,
    string ExpiryAction,
    bool IsActive
) : IRequest<Result>;
