namespace Core.Infrastructure.RowLevelSecurity.Provisioning;

/// <summary>
/// Per-module live Row-Level Security coverage report (serialized to camelCase JSON
/// matching <c>RlsModuleCoverage</c> in <c>scripe db rls</c>).
/// </summary>
public sealed record RlsModuleCoverageReport(
    string Module,
    string Schema,
    int TotalTables,
    int ProtectedTables,
    int ForcedTables,
    IReadOnlyList<string> MissingPolicies,
    string Status
);
