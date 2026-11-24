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
    /// Irreversibly replaces all PII fields for the given subject with anonymized tokens within the specified tenant scope.
    /// When <paramref name="tenantId"/> is non-null, implementations MUST restrict all mutations to that tenant.
    /// Must be idempotent — calling twice on an already-anonymized subject is safe.
    /// </summary>
    Task<AnonymizationResult> AnonymizeUserDataAsync(
        Guid subjectId,
        SubjectType subjectType,
        string anonymizedToken,
        Guid? tenantId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Enforces a retention policy for the given category across all module data for the tenant.
    /// Implementation should find data older than retentionDays and apply the expiryAction (Anonymize/Delete).
    ///
    /// <para>
    /// <b><paramref name="category"/> is a stringified <c>RetentionCategory</c> member name.</b> It
    /// arrives as a string because <c>RetentionCategory</c> lives in Compliance's domain and Core
    /// cannot reference a module — so the vocabulary is NOT compiler-checked at this seam. Every
    /// implementer must therefore compare against a known set and return
    /// <see cref="RetentionEnforcementOutcome.NotApplicable"/> for anything it does not recognise,
    /// rather than falling through to a silent zero. Two implementers previously hand-wrote category
    /// strings that matched no member, and both went unnoticed because a silent zero is
    /// indistinguishable from "nothing was old enough".
    /// </para>
    ///
    /// <para>
    /// Must NOT report work it did not do. A count is written verbatim onto a persisted
    /// <c>RetentionExecution</c> row and shown to administrators as evidence a retention obligation
    /// was met; a placeholder number there is a fabricated compliance record.
    /// </para>
    /// </summary>
    Task<RetentionEnforcementOutcome> EnforceRetentionPolicyAsync(
        Guid tenantId,
        string category,
        int retentionDays,
        string expiryAction,
        CancellationToken ct = default
    );
}
