namespace Core.Infrastructure.RowLevelSecurity.Provisioning;

/// <summary>
/// A single ordered, idempotent DDL statement generated for Row-Level Security provisioning.
/// </summary>
/// <param name="Category">Logical stage (for example, <c>Bootstrap</c>, <c>TablePolicy</c>, <c>SecurityPolicy</c>, <c>MigrationsLockdown</c>, <c>DevRole</c>).</param>
/// <param name="TargetObject">Schema-qualified object or role targeted by this statement.</param>
/// <param name="Description">Human-readable description of what this statement configures.</param>
/// <param name="Sql">Executable provider-specific DDL statement.</param>
public sealed record RlsDdlStatement(
    string Category,
    string TargetObject,
    string Description,
    string Sql
);
