namespace Core.Application.Abstractions.Compliance;

/// <summary>
/// Implemented by each module to restrict or unrestrict data processing for a subject.
/// Used for DSR Restriction requests (GDPR Art. 18 / CCPA equivalent).
/// When restricted, the module must stop all non-essential processing of the subject's data.
/// </summary>
public interface IUserDataRestrictor
{
    /// <summary>Unique module name (e.g., "Identity", "Entitlements").</summary>
    string ModuleName { get; }

    /// <summary>
    /// Marks the subject's data as restricted within the specified tenant scope — no profiling, analytics, or non-essential processing.
    /// Must be idempotent.
    /// </summary>
    Task<RestrictionResult> RestrictUserDataAsync(
        Guid subjectId,
        SubjectType subjectType,
        Guid? tenantId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Removes the restriction flag within the specified tenant scope — resumes normal processing.
    /// Must be idempotent.
    /// </summary>
    Task<RestrictionResult> UnrestrictUserDataAsync(
        Guid subjectId,
        SubjectType subjectType,
        Guid? tenantId,
        CancellationToken ct = default
    );
}
