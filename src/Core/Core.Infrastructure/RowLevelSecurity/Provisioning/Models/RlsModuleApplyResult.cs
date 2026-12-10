using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Database;

namespace Core.Infrastructure.RowLevelSecurity.Provisioning;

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
