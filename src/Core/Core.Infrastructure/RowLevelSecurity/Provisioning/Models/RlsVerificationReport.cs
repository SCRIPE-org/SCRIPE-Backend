namespace Core.Infrastructure.RowLevelSecurity.Provisioning;

/// <summary>
/// Full structured output of <c>--rls-status</c> and <c>--rls-verify</c> (serialized to camelCase JSON
/// matching <c>RlsHostPayload</c> in <c>scripe-cli/src/commands/db-rls.ts</c>).
/// </summary>
public sealed record RlsVerificationReport(
    bool Ok,
    string Command,
    string Environment,
    string Provider,
    string Mode,
    RlsRolePostureReport Role,
    double CoveragePercent,
    bool? CanaryIsolationPassed,
    string? CanaryTable,
    IReadOnlyList<RlsModuleCoverageReport> Modules,
    IReadOnlyList<string> Errors
);
