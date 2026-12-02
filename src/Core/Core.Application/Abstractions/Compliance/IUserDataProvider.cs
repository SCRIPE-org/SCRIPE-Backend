namespace Core.Application.Abstractions.Compliance;

/// <summary>
/// Implemented by each module to contribute its PII data for DSR export requests.
/// Resolved via IEnumerable&lt;IUserDataProvider&gt; — all registered providers are called.
/// Missing modules (not installed) simply have no registered provider and are skipped.
/// </summary>
public interface IUserDataProvider
{
    /// <summary>Unique module name shown in the export report (e.g., "Identity", "Entitlements").</summary>
    string ModuleName { get; }

    /// <summary>
    /// Exports all PII data this module holds for the given subject within the specified tenant scope.
    /// When <paramref name="tenantId"/> is non-null, implementations MUST restrict all queries to that tenant.
    /// Must be read-only and safe to call concurrently.
    /// </summary>
    Task<UserDataExportSection> ExportUserDataAsync(
        Guid subjectId,
        SubjectType subjectType,
        Guid? tenantId,
        CancellationToken ct = default
    );
}
