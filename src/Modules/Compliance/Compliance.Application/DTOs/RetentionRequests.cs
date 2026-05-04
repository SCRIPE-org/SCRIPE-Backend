namespace Compliance.Application.DTOs;

public record CreateRetentionPolicyRequest(
    string Category,
    string Name,
    string? Description,
    int RetentionDays,
    string ExpiryAction,
    bool IsActive
);
