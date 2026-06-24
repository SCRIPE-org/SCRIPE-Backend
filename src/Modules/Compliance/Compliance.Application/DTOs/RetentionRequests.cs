namespace Compliance.Application.DTOs;

/// <summary>
/// Defines utility methods and parameters for the Create Retention Policy Request component within the identity, billing, or system layers.
/// </summary>
public record CreateRetentionPolicyRequest(
    string Category,
    string Name,
    string? Description,
    int RetentionDays,
    string ExpiryAction,
    bool IsActive
);
