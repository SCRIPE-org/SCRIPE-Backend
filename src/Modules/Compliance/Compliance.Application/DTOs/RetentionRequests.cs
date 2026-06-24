namespace Compliance.Application.DTOs;

/// <summary>
/// Data transfer object representing a create retention policy request.
/// </summary>
public record CreateRetentionPolicyRequest(
    string Category,
    string Name,
    string? Description,
    int RetentionDays,
    string ExpiryAction,
    bool IsActive
);
