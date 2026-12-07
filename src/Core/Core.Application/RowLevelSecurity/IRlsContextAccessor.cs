namespace Core.Application.RowLevelSecurity;

/// <summary>
/// Resolves the current ambient <see cref="RlsSessionContextSnapshot"/> from the active user identity,
/// tenant drill-down context, hierarchy read scope, and RLS elevation scope.
/// </summary>
public interface IRlsContextAccessor
{
    /// <summary>
    /// Captures an immutable snapshot of the active Row-Level Security session context.
    /// </summary>
    /// <returns>The current <see cref="RlsSessionContextSnapshot"/>.</returns>
    RlsSessionContextSnapshot Capture();
}
