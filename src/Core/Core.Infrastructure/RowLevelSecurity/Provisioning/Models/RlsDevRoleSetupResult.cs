namespace Core.Infrastructure.RowLevelSecurity.Provisioning;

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
