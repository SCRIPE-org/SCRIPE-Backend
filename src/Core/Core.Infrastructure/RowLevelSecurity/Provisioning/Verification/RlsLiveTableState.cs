namespace Core.Infrastructure.RowLevelSecurity.Provisioning.Verification;

/// <summary>
/// Live catalog Row-Level Security posture observed for a single relational table.
/// </summary>
internal sealed record RlsLiveTableState(
    bool RlsEnabled,
    bool RlsForced,
    int PolicyCount,
    bool WriteProtected,
    string? DiagnosticDetail = null
);
