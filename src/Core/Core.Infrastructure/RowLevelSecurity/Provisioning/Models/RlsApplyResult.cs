namespace Core.Infrastructure.RowLevelSecurity.Provisioning;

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
