using Core.Domain.RowLevelSecurity;

namespace Core.Application.RowLevelSecurity;

/// <summary>
/// Manages scoped, audited Row-Level Security elevation frames on the current async execution flow.
/// Supports nested scopes and automatically restores prior isolation state on disposal.
/// </summary>
public interface IRlsElevationScope
{
    /// <summary>
    /// Gets the active elevation reason on the current async execution context,
    /// or <see cref="RlsElevationReason.None"/> when standard tenant isolation is in effect.
    /// </summary>
    RlsElevationReason CurrentReason { get; }

    /// <summary>
    /// Gets the audit justification associated with the active elevation scope, if any.
    /// </summary>
    string? CurrentJustification { get; }

    /// <summary>
    /// Gets a value indicating whether an RLS elevation scope is currently active.
    /// </summary>
    bool IsElevated { get; }

    /// <summary>
    /// Begins a nested Row-Level Security elevation scope with an explicit audited reason and justification.
    /// Disposing the returned handle restores the previous scope state.
    /// </summary>
    /// <param name="reason">The explicit reason authorizing temporary elevation; must not be <see cref="RlsElevationReason.None"/>.</param>
    /// <param name="justification">Human-readable audit justification naming the operation or invariant requiring elevation.</param>
    /// <returns>An <see cref="IDisposable"/> handle that restores the prior elevation state when disposed.</returns>
    IDisposable Begin(RlsElevationReason reason, string justification);

    /// <summary>
    /// Temporarily restores standard fail-closed tenant-scoped RLS isolation
    /// (<see cref="RlsElevationReason.None"/>) inside an elevated scope.
    /// Disposing the returned handle restores the previous scope state.
    /// </summary>
    /// <param name="justification">Human-readable audit justification naming the tenant-scoped operation.</param>
    /// <returns>An <see cref="IDisposable"/> handle that restores the prior elevation state when disposed.</returns>
    IDisposable Suppress(string justification);
}
