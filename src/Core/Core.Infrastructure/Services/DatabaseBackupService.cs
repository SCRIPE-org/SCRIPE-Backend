using Core.Application.Abstractions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Services;

/// <summary>
/// Database backup service that generates provider-specific backup commands.
/// Supports SQL Server (BACKUP DATABASE), PostgreSQL (pg_dump), and Oracle (expdp).
/// Backup files are stored locally or to a configurable blob storage path.
/// </summary>
public sealed class DatabaseBackupService : IBackupService
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<DatabaseBackupService> _logger;
    private readonly string _backupDirectory;

    public DatabaseBackupService(
        IConfiguration configuration,
        ILogger<DatabaseBackupService> logger
    )
    {
        _configuration = configuration;
        _logger = logger;
        _backupDirectory =
            configuration["Backup:Directory"]
            ?? Path.Combine(AppContext.BaseDirectory, "backups");

        if (!Directory.Exists(_backupDirectory))
            Directory.CreateDirectory(_backupDirectory);
    }

    public async Task<BackupResult> CreateBackupAsync(
        string moduleName,
        string? outputPath = null,
        CancellationToken ct = default
    )
    {
        var startTime = DateTime.UtcNow;
        var provider = _configuration["Database:Provider"] ?? "SqlServer";
        var connectionString = ResolveConnectionString(moduleName);

        if (string.IsNullOrEmpty(connectionString))
        {
            return new BackupResult(
                false,
                moduleName,
                string.Empty,
                0,
                startTime,
                TimeSpan.Zero,
                $"No connection string found for module '{moduleName}'"
            );
        }

        var timestamp = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss");
        var fileName = $"nexora_{moduleName.ToLowerInvariant()}_{timestamp}.bak";
        var filePath = outputPath ?? Path.Combine(_backupDirectory, fileName);

        _logger.LogInformation(
            "Starting {Provider} backup for module {Module} to {Path}",
            provider,
            moduleName,
            filePath
        );

        try
        {
            var backupCommand = provider.ToLowerInvariant() switch
            {
                "sqlserver"
                    => GenerateSqlServerBackupCommand(connectionString, filePath),
                "postgresql" or "postgres"
                    => GeneratePostgresBackupCommand(connectionString, filePath),
                "oracle" => GenerateOracleBackupCommand(connectionString, filePath),
                _
                    => throw new NotSupportedException(
                        $"Backup not supported for provider '{provider}'"
                    ),
            };

            await ExecuteBackupCommandAsync(backupCommand, ct);

            var fileInfo = new FileInfo(filePath);
            var duration = DateTime.UtcNow - startTime;

            _logger.LogInformation(
                "Backup completed for {Module}: {Size:F2}MB in {Duration:F2}s",
                moduleName,
                fileInfo.Length / (1024.0 * 1024.0),
                duration.TotalSeconds
            );

            return new BackupResult(
                true,
                moduleName,
                filePath,
                fileInfo.Length,
                startTime,
                duration
            );
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Backup failed for module {Module}", moduleName);
            return new BackupResult(
                false,
                moduleName,
                filePath,
                0,
                startTime,
                DateTime.UtcNow - startTime,
                ex.Message
            );
        }
    }

    public async Task<IReadOnlyList<BackupResult>> CreateAllBackupsAsync(
        string? outputDirectory = null,
        CancellationToken ct = default
    )
    {
        var results = new List<BackupResult>();
        var modules = GetConfiguredModules();

        foreach (var module in modules)
        {
            ct.ThrowIfCancellationRequested();

            var outputPath =
                outputDirectory != null
                    ? Path.Combine(
                        outputDirectory,
                        $"nexora_{module.ToLowerInvariant()}_{DateTime.UtcNow:yyyyMMdd_HHmmss}.bak"
                    )
                    : null;

            var result = await CreateBackupAsync(module, outputPath, ct);
            results.Add(result);
        }

        return results.AsReadOnly();
    }

    public Task<BackupResult> RestoreBackupAsync(
        string moduleName,
        string backupFilePath,
        CancellationToken ct = default
    )
    {
        _logger.LogWarning(
            "Restore requested for {Module} from {Path} — manual verification required",
            moduleName,
            backupFilePath
        );

        // Restore operations require human oversight in production
        return Task.FromResult(
            new BackupResult(
                false,
                moduleName,
                backupFilePath,
                0,
                DateTime.UtcNow,
                TimeSpan.Zero,
                "Restore operations require manual execution for safety. "
                    + "Use the backup file with your database provider's restore tool."
            )
        );
    }

    public Task<IReadOnlyList<BackupInfo>> ListBackupsAsync(
        string? moduleName = null,
        CancellationToken ct = default
    )
    {
        var provider = _configuration["Database:Provider"] ?? "SqlServer";
        var files = Directory.GetFiles(_backupDirectory, "nexora_*.bak");

        var backups = files
            .Where(f =>
                moduleName == null
                || Path.GetFileName(f)
                    .Contains(moduleName, StringComparison.OrdinalIgnoreCase)
            )
            .Select(f =>
            {
                var fi = new FileInfo(f);
                var parts = Path.GetFileNameWithoutExtension(f).Split('_');
                var module = parts.Length > 1 ? parts[1] : "Unknown";
                return new BackupInfo(module, f, fi.Length, fi.CreationTimeUtc, provider);
            })
            .OrderByDescending(b => b.CreatedAt)
            .ToList();

        return Task.FromResult<IReadOnlyList<BackupInfo>>(backups.AsReadOnly());
    }

    public Task<int> CleanupOldBackupsAsync(
        TimeSpan retentionPeriod,
        CancellationToken ct = default
    )
    {
        var cutoff = DateTime.UtcNow - retentionPeriod;
        var files = Directory.GetFiles(_backupDirectory, "nexora_*.bak");
        var deleted = 0;

        foreach (var file in files)
        {
            ct.ThrowIfCancellationRequested();
            var fi = new FileInfo(file);
            if (fi.CreationTimeUtc < cutoff)
            {
                fi.Delete();
                deleted++;
                _logger.LogInformation("Deleted old backup: {File}", fi.Name);
            }
        }

        _logger.LogInformation("Cleanup complete: deleted {Count} old backups", deleted);
        return Task.FromResult(deleted);
    }

    // ── Private Helpers ─────────────────────────────────────────────────

    private string? ResolveConnectionString(string moduleName)
    {
        // Multi-DB: check module-specific connection string first
        var moduleConn = _configuration[$"Database:Modules:{moduleName}"];
        if (!string.IsNullOrEmpty(moduleConn))
            return moduleConn;

        // Single-DB: use the default connection string
        return _configuration["Database:ConnectionString"];
    }

    private IReadOnlyList<string> GetConfiguredModules()
    {
        var modules = new List<string>();

        var moduleSection = _configuration.GetSection("Database:Modules");
        if (moduleSection.Exists())
        {
            modules.AddRange(moduleSection.GetChildren().Select(c => c.Key));
        }
        else
        {
            // Single-DB mode: backup once with "Nexora" module name
            modules.Add("Nexora");
        }

        return modules;
    }

    private static string GenerateSqlServerBackupCommand(
        string connectionString,
        string outputPath
    )
    {
        var dbName = ExtractDatabaseName(connectionString);
        return $"BACKUP DATABASE [{dbName}] TO DISK = N'{outputPath}' "
            + "WITH FORMAT, COMPRESSION, STATS = 10, CHECKSUM";
    }

    private static string GeneratePostgresBackupCommand(
        string connectionString,
        string outputPath
    )
    {
        var dbName = ExtractDatabaseName(connectionString);
        return $"pg_dump -Fc -Z 9 -f \"{outputPath}\" \"{dbName}\"";
    }

    private static string GenerateOracleBackupCommand(
        string connectionString,
        string outputPath
    )
    {
        return $"expdp directory=BACKUP_DIR dumpfile={Path.GetFileName(outputPath)} "
            + "schemas=NEXORA compression=ALL";
    }

    private async Task ExecuteBackupCommandAsync(string command, CancellationToken ct)
    {
        // For SQL Server, execute via ADO.NET; for pg_dump/expdp, execute as process
        var provider = (_configuration["Database:Provider"] ?? "SqlServer").ToLowerInvariant();

        if (provider == "sqlserver")
        {
            var connectionString = _configuration["Database:ConnectionString"]!;
            using var connection = new Microsoft.Data.SqlClient.SqlConnection(connectionString);
            await connection.OpenAsync(ct);
            connection.InfoMessage += (_, e) =>
                _logger.LogDebug("SQL Server backup: {Message}", e.Message);

            using var cmd = connection.CreateCommand();
            cmd.CommandText = command;
            cmd.CommandTimeout = 3600; // 1 hour
            await cmd.ExecuteNonQueryAsync(ct);
        }
        else
        {
            _logger.LogInformation(
                "Generated backup command for manual execution: {Command}",
                command
            );
            // For non-SQL-Server providers, generate the command for the operator to run
            // In production, this would use Process.Start or a dedicated backup agent
            await Task.CompletedTask;
        }
    }

    private static string ExtractDatabaseName(string connectionString)
    {
        var parts = connectionString.Split(';');
        foreach (var part in parts)
        {
            var kv = part.Split('=', 2);
            if (kv.Length == 2)
            {
                var key = kv[0].Trim().ToLowerInvariant();
                if (
                    key is "database"
                        or "initial catalog"
                        or "dbname"
                )
                {
                    return kv[1].Trim();
                }
            }
        }

        return "nexora";
    }
}
