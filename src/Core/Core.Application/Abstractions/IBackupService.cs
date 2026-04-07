namespace Core.Application.Abstractions;

/// <summary>
/// Abstraction for database backup operations.
/// Implementations handle provider-specific backup logic (SQL Server, PostgreSQL, Oracle).
/// </summary>
public interface IBackupService
{
    /// <summary>
    /// Creates a full database backup for the specified module.
    /// </summary>
    /// <param name="moduleName">Target module (e.g., "Identity", "Entitlements").</param>
    /// <param name="outputPath">Destination path for the backup file.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Result containing the backup file path and metadata.</returns>
    Task<BackupResult> CreateBackupAsync(string moduleName, string? outputPath = null, CancellationToken ct = default);

    /// <summary>
    /// Creates a full backup of ALL module databases.
    /// </summary>
    Task<IReadOnlyList<BackupResult>> CreateAllBackupsAsync(string? outputDirectory = null, CancellationToken ct = default);

    /// <summary>
    /// Restores a database from a backup file.
    /// </summary>
    Task<BackupResult> RestoreBackupAsync(string moduleName, string backupFilePath, CancellationToken ct = default);

    /// <summary>
    /// Lists available backups for a module.
    /// </summary>
    Task<IReadOnlyList<BackupInfo>> ListBackupsAsync(string? moduleName = null, CancellationToken ct = default);

    /// <summary>
    /// Deletes backups older than the specified retention period.
    /// </summary>
    Task<int> CleanupOldBackupsAsync(TimeSpan retentionPeriod, CancellationToken ct = default);
}

/// <summary>Result of a backup or restore operation.</summary>
public record BackupResult(
    bool Success,
    string ModuleName,
    string FilePath,
    long FileSizeBytes,
    DateTime CreatedAt,
    TimeSpan Duration,
    string? ErrorMessage = null);

/// <summary>Metadata about an existing backup file.</summary>
public record BackupInfo(
    string ModuleName,
    string FilePath,
    long FileSizeBytes,
    DateTime CreatedAt,
    string Provider);
