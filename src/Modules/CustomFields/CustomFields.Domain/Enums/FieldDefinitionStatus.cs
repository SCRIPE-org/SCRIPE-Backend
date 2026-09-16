namespace CustomFields.Domain.Enums;

/// <summary>
/// Lifecycle status of a FieldDefinition, mirrored at the definition level for
/// quick filtering/listing (the authoritative per-version state lives on
/// FieldVersion.Status -- this is a denormalized "current" pointer, same
/// relationship as Entitlements.Domain.Entities.TenantPlan.Status vs
/// TenantPlanVersion.Status). Transitions are forward-only and monotonic by
/// ordinal (Draft(0) -> Published(1) -> Deprecated(2) -> Archived(3));
/// skipping a state is allowed (e.g. an unpublished Draft can go straight to
/// Archived), but no backward transition is ever valid. Enforced by the
/// command handler that performs the transition (a later wave -- nothing in
/// this wave mutates this column), not by a DB constraint -- same convention
/// as Entitlements.Domain.Entities.PlanStatus.
/// </summary>
public enum FieldDefinitionStatus
{
    Draft = 0,
    Published = 1,
    Deprecated = 2,
    Archived = 3,
}
