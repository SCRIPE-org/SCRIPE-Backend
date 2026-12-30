namespace Identity.Application.Queries.Menu;

/// <summary>
/// Evaluates live workspace and menu accessibility for the authenticated user in the active request context.
/// </summary>
public interface IMenuAccessEvaluationService
{
    /// <summary>
    /// Evaluates accessible workspaces, unlocked entitlements, and authorized menu slugs for the current operational user.
    /// </summary>
    Task<MenuAccessEvaluationResult> EvaluateForCurrentUserAsync(CancellationToken ct = default);
}
