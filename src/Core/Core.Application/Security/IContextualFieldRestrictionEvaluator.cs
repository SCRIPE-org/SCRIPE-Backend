namespace Core.Application.Security;

/// <summary>
/// Domain-agnostic runtime context supplied to contextual field-level security evaluators.
/// </summary>
/// <param name="Resource">Canonical normalized resource key (e.g., <c>admins</c>, <c>academy.athletes</c>).</param>
/// <param name="TenantId">Active tenant identifier when scoped to a tenant.</param>
/// <param name="SubjectId">Optional target entity or subject identifier being accessed or mutated.</param>
/// <param name="ActorUserId">Optional authenticated actor identifier.</param>
/// <param name="SubjectType">Optional logical classification of the target subject.</param>
/// <param name="Attributes">Optional domain-neutral key/value context attributes for evaluator inspection.</param>
public sealed record FieldRestrictionContext(
    string Resource,
    Guid? TenantId = null,
    Guid? SubjectId = null,
    Guid? ActorUserId = null,
    string? SubjectType = null,
    IReadOnlyDictionary<string, string?>? Attributes = null
);

/// <summary>
/// Evaluates additional context-dependent field restrictions beyond static role-permission grants.
/// Implementations belong to owning modules and must remain additive (restricting fields cleanly
/// without weakening PBAC/FLS role restrictions).
/// </summary>
public interface IContextualFieldRestrictionEvaluator
{
    /// <summary>
    /// Returns <see langword="true"/> when this evaluator applies to <paramref name="context"/>.
    /// </summary>
    bool CanEvaluate(FieldRestrictionContext context);

    /// <summary>
    /// Resolves field names that must be redacted or blocked for <paramref name="context"/>.
    /// </summary>
    Task<IReadOnlySet<string>> GetRestrictedFieldsAsync(
        FieldRestrictionContext context,
        CancellationToken ct = default
    );
}
