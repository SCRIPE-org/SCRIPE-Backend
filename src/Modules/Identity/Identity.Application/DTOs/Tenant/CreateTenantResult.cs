namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Result of tenant creation — includes admin info and account setup URL.
/// SubscriptionId is always populated (edition is required).
/// EditionAssignmentError is set if the Saga step 2 failed — admin can retry from subscription tab.
/// </summary>
public sealed record CreateTenantResult(
    string TenantId, // Encrypted
    string AdminId, // Encrypted
    string AdminUsername, // e.g., "acme_admin"
    string AdminEmail, // e.g., "john@acme.com"
    string AccountSetupUrl, // Token-based setup link for password creation
    string? SubscriptionId, // Encrypted subscription ID (null only if Saga step 2 failed)
    string? EditionAssignmentError = null // Set when edition assignment Saga step fails (non-fatal)
);
