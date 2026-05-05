namespace Core.Application.Abstractions.Compliance;

/// <summary>
/// Implemented by each module to irreversibly anonymize PII fields for a data subject.
/// Called during DSR Erasure execution. Anonymization is PERMANENT and cannot be undone.
/// Each module replaces PII fields with ANONYMIZED-{anonymizedToken} (a stable hash of the subject ID).
/// </summary>
public interface IUserDataAnonymizer
{
    /// <summary>Unique module name (e.g., "Identity", "Entitlements").</summary>
    string ModuleName { get; }

    /// <summary>
    /// Irreversibly replaces all PII fields for the given subject with anonymized tokens.
    /// Must be idempotent — calling twice on an already-anonymized subject is safe.
    /// </summary>
    Task<AnonymizationResult> AnonymizeUserDataAsync(
        Guid subjectId,
        SubjectType subjectType,
        string anonymizedToken,
        CancellationToken ct = default
    );

    /// <summary>
    /// Enforces a retention policy for the given category across all module data for the tenant.
    /// Implementation should find data older than retentionDays and apply the expiryAction (Anonymize/Delete).
    /// Returns the number of records processed.
    /// </summary>
    Task<int> EnforceRetentionPolicyAsync(
        Guid tenantId,
        string category,
        int retentionDays,
        string expiryAction,
        CancellationToken ct = default
    );
}
