using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Core.Infrastructure.RowLevelSecurity.Provisioning;

/// <summary>
/// Generates and idempotently executes multi-database Row-Level Security (RLS) DDL policies
/// across PostgreSQL, SQL Server, and Oracle using compiled EF Core <see cref="IModel"/> metadata
/// and <see cref="RlsPolicyRegistry"/> classifications.
/// </summary>
public interface IRlsPolicyProvisioner
{
    /// <summary>
    /// Builds provider-level bootstrap statements (PostgreSQL <c>core.rls_*()</c> helpers and
    /// <c>__EFMigrationsHistory</c> lockdown; SQL Server <c>[rls]</c> schema; Oracle
    /// <c>SCRIPE_RLS_CTX</c> + <c>SCRIPE_RLS_PKG</c>).
    /// </summary>
    IReadOnlyList<RlsDdlStatement> BuildBootstrapStatements(DatabaseProvider provider);

    /// <summary>
    /// Builds a deterministic, idempotent DDL plan for a single module DbContext from its compiled
    /// provider EF Core <see cref="IModel"/>.
    /// </summary>
    RlsModuleDdlPlan BuildModulePlan(
        IModel model,
        string moduleName,
        DatabaseProvider provider,
        RlsEnforcementMode mode
    );

    /// <summary>
    /// Builds idempotent local-development least-privilege role setup statements
    /// (<c>scripe_app</c> with <c>NOSUPERUSER NOBYPASSRLS</c> and <c>scripe_migrator</c>).
    /// When <paramref name="grantsOnly"/> is <see langword="true"/>, skips <c>CREATE/ALTER ROLE</c>
    /// and emits only role-posture verification plus schema, table, sequence, and default-privilege grants.
    /// </summary>
    IReadOnlyList<RlsDdlStatement> BuildDevRoleSetupSql(
        DatabaseProvider provider,
        string appRoleName = "scripe_app",
        string migratorRoleName = "scripe_migrator",
        string? appRolePassword = null,
        string? migratorRolePassword = null,
        bool grantsOnly = false
    );

    /// <summary>
    /// Applies (or previews when <paramref name="dryRun"/> is true) bootstrap and per-module RLS DDL
    /// across the specified target modules (or all registered modules when <paramref name="moduleName"/> is null).
    /// </summary>
    Task<RlsApplyResult> ApplyAsync(
        IServiceProvider serviceProvider,
        string? moduleName,
        RlsEnforcementMode mode,
        string environmentName,
        bool dryRun = false,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Provisions (or previews when <paramref name="dryRun"/> is true) local development least-privilege
    /// runtime and migrator database roles. Prohibited in Production environments.
    /// When <paramref name="grantsOnly"/> is <see langword="true"/>, skips role creation/alteration
    /// and applies only schema/table/sequence/default-privilege grants after verifying role posture.
    /// </summary>
    Task<RlsDevRoleSetupResult> SetupDevRoleAsync(
        string environmentName,
        bool dryRun = false,
        string appRoleName = "scripe_app",
        string migratorRoleName = "scripe_migrator",
        string? appRolePassword = null,
        string? migratorRolePassword = null,
        bool grantsOnly = false,
        string? moduleName = null,
        CancellationToken cancellationToken = default
    );
}
