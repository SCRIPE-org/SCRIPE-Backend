using Core.Infrastructure.Database;

namespace Core.Infrastructure.RowLevelSecurity;

/// <summary>
/// Captures the outcome of a database runtime role RLS privilege verification probe.
/// </summary>
/// <param name="Skipped">True when verification was skipped (for example, non-relational provider or RLS disabled).</param>
/// <param name="Provider">Resolved database provider, if relational.</param>
/// <param name="DatabasePrincipal">Connected database login or role name, if probed.</param>
/// <param name="HasBypassPrivilege">True if the runtime principal holds privileges that bypass database RLS.</param>
/// <param name="Detail">Human-readable diagnostic detail describing the privilege check result.</param>
public sealed record RlsRoleVerificationResult(
    bool Skipped,
    DatabaseProvider? Provider,
    string? DatabasePrincipal,
    bool HasBypassPrivilege,
    string Detail
);
