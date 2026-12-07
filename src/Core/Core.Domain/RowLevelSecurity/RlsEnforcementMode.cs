namespace Core.Domain.RowLevelSecurity;

/// <summary>
/// Controls runtime enforcement behavior for database and EF Core Row-Level Security guards.
/// </summary>
public enum RlsEnforcementMode
{
    /// <summary>
    /// Disables RLS session context stamping, startup role verification, and write-guard checks.
    /// </summary>
    Off = 0,

    /// <summary>
    /// Stamps RLS session context and logs violations or unrestricted runtime roles as warnings without blocking execution.
    /// </summary>
    Audit = 1,

    /// <summary>
    /// Enforces fail-closed RLS session stamping, write-side tenant guards, and startup runtime role verification.
    /// </summary>
    Enforce = 2,
}
