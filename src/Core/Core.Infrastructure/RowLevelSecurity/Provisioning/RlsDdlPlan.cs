using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Database;

namespace Core.Infrastructure.RowLevelSecurity.Provisioning;

/// <summary>
/// A single ordered, idempotent DDL statement generated for Row-Level Security provisioning.
/// </summary>
/// <param name="Category">Logical stage (for example, <c>Bootstrap</c>, <c>TablePolicy</c>, <c>SecurityPolicy</c>, <c>MigrationsLockdown</c>, <c>DevRole</c>).</param>
/// <param name="TargetObject">Schema-qualified object or role targeted by this statement.</param>
/// <param name="Description">Human-readable description of what this statement configures.</param>
/// <param name="Sql">Executable provider-specific DDL statement.</param>
public sealed record RlsDdlStatement(
    string Category,
    string TargetObject,
    string Description,
    string Sql
);

/// <summary>
/// Complete ordered DDL plan for a single SCRIPE module DbContext.
/// </summary>
/// <param name="ModuleName">Canonical module name (for example, <c>Core</c>, <c>Identity</c>, <c>CRM</c>).</param>
/// <param name="Provider">Target database provider.</param>
/// <param name="Mode">Target enforcement mode (<see cref="RlsEnforcementMode.Off"/>, <see cref="RlsEnforcementMode.Audit"/>, or <see cref="RlsEnforcementMode.Enforce"/>).</param>
/// <param name="Schema">Default schema for the module.</param>
/// <param name="ResolvedTables">All tables resolved from the compiled EF Core <see cref="Microsoft.EntityFrameworkCore.Metadata.IModel"/>.</param>
/// <param name="Statements">Ordered idempotent DDL statements to execute.</param>
public sealed record RlsModuleDdlPlan(
    string ModuleName,
    DatabaseProvider Provider,
    RlsEnforcementMode Mode,
    string Schema,
    IReadOnlyList<ResolvedRlsTableSpec> ResolvedTables,
    IReadOnlyList<RlsDdlStatement> Statements
)
{
    /// <summary>
    /// Gets the number of tables requiring RLS policies (all tiers except <see cref="RlsTableTier.PlatformGlobal"/>).
    /// </summary>
    public int ProtectedTableCount => ResolvedTables.Count(t => t.RequiresRlsPolicy);

    /// <summary>
    /// Gets the number of explicitly exempt global tables (<see cref="RlsTableTier.PlatformGlobal"/>).
    /// </summary>
    public int GlobalExemptTableCount => ResolvedTables.Count(t => !t.RequiresRlsPolicy);
}

/// <summary>
/// Outcome of applying (or dry-run planning) RLS DDL for a single module.
/// </summary>
/// <param name="ModuleName">Canonical module name.</param>
/// <param name="Schema">Primary schema for the module.</param>
/// <param name="Provider">Database provider.</param>
/// <param name="Mode">Enforcement mode applied.</param>
/// <param name="TotalTables">Total mapped tables in the module.</param>
/// <param name="ProtectedTables">Tables configured with RLS policies.</param>
/// <param name="StatementCount">Total DDL statements planned/executed.</param>
/// <param name="DryRun">True when DDL was generated and returned without executing against the database.</param>
/// <param name="Succeeded">True when execution completed without error.</param>
/// <param name="Error">Optional error message if application failed.</param>
/// <param name="Statements">Generated DDL statements.</param>
public sealed record RlsModuleApplyResult(
    string ModuleName,
    string Schema,
    DatabaseProvider Provider,
    RlsEnforcementMode Mode,
    int TotalTables,
    int ProtectedTables,
    int StatementCount,
    bool DryRun,
    bool Succeeded,
    string? Error,
    IReadOnlyList<RlsDdlStatement> Statements
);

/// <summary>
/// Aggregate outcome of an RLS policy provisioning run across one or more modules.
/// </summary>
public sealed record RlsApplyResult(
    bool Ok,
    string Environment,
    string Provider,
    string Mode,
    bool DryRun,
    int BootstrapStatementCount,
    IReadOnlyList<RlsDdlStatement> BootstrapStatements,
    IReadOnlyList<RlsModuleApplyResult> Modules,
    IReadOnlyList<string> Errors
);

/// <summary>
/// Outcome of provisioning local development least-privilege database roles (<c>scripe_app</c> and <c>scripe_migrator</c>).
/// </summary>
public sealed record RlsDevRoleSetupResult(
    bool Ok,
    string Environment,
    string Provider,
    bool DryRun,
    string RuntimeRoleName,
    string MigratorRoleName,
    IReadOnlyList<RlsDdlStatement> Statements,
    IReadOnlyList<string> Errors
);
