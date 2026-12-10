using Core.Infrastructure.Database;

namespace Core.Infrastructure.RowLevelSecurity.Provisioning.Verification;

/// <summary>
/// Metadata identifying a zero-FK protected table usable for a self-contained rolled-back synthetic
/// fail-closed canary when all tenant tables in a fresh database are empty.
/// </summary>
internal sealed record RlsSyntheticCanaryTarget(
    string ModuleName,
    DatabaseProvider Provider,
    string Schema,
    string TableName,
    bool IsSequenceCounter,
    IReadOnlyDictionary<string, string> Columns
);
