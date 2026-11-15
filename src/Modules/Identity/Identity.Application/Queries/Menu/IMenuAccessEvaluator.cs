namespace Identity.Application.Queries.Menu;

/// <summary>
/// Single authoritative evaluator shared by navigation, routes, and workspace queries.
/// </summary>
public interface IMenuAccessEvaluator
{
    /// <summary>
    /// Evaluates workspaces, menu items, and canonical route descriptors consistently.
    /// </summary>
    Task<MenuAccessEvaluationResult> EvaluateAsync(
        MenuAccessEvaluationContext context,
        CancellationToken ct = default
    );
}
