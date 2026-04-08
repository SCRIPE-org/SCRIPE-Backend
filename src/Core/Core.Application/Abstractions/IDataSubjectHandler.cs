namespace Core.Application.Abstractions;

/// <summary>
/// Contract for modules to register their PII fields and handle Data Subject Requests.
/// Each module implements this to participate in the GDPR DSR workflow.
///
/// Flow:
/// 1. DsrExecutionJob calls ScanAsync() to discover PII across all modules
/// 2. Admin reviews scan results
/// 3. DsrExecutionJob calls ExecuteErasureAsync() / ExecuteAnonymizationAsync()
/// 4. Module handles its own data according to its registered fields
/// </summary>
public interface IDataSubjectHandler
{
    /// <summary>
    /// Module name (e.g., "Identity", "Entitlements").
    /// </summary>
    string ModuleName { get; }

    /// <summary>
    /// Scans the module for all PII associated with the given email or user ID.
    /// Returns a report of found PII fields and their values.
    /// </summary>
    Task<DataSubjectScanResult> ScanAsync(
        string email,
        Guid? userId,
        Guid tenantId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Executes erasure (anonymization or deletion) of all PII for the given subject.
    /// Returns a log of actions taken.
    /// </summary>
    Task<DataSubjectExecutionResult> ExecuteErasureAsync(
        string email,
        Guid? userId,
        Guid tenantId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Exports all PII for the given subject (for data portability / access requests).
    /// Returns data as a structured dictionary.
    /// </summary>
    Task<Dictionary<string, object?>> ExportDataAsync(
        string email,
        Guid? userId,
        Guid tenantId,
        CancellationToken ct = default
    );
}

/// <summary>
/// Result of scanning a module for PII associated with a data subject.
/// </summary>
public record DataSubjectScanResult(
    string ModuleName,
    bool HasData,
    List<string> FoundFields,
    int AffectedRecordCount
);

/// <summary>
/// Result of executing erasure in a module.
/// </summary>
public record DataSubjectExecutionResult(
    string ModuleName,
    string ActionTaken,
    List<string> ProcessedFields,
    int AffectedRecordCount,
    bool Success,
    string? ErrorMessage = null
);
