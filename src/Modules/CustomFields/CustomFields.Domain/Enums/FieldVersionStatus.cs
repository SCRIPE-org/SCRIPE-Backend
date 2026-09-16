namespace CustomFields.Domain.Enums;

/// <summary>
/// Lifecycle status of one FieldVersion (an immutable schema snapshot child
/// of a FieldDefinition). Draft = not yet live, safe to edit destructively.
/// Published = the version tenants and their end users interact with;
/// exactly one version per FieldDefinition should be Published at a time,
/// enforced procedurally by a later wave's publish handler (archive-or-
/// deprecate the prior Published version, then flip the new one), not by a
/// DB constraint -- same "only one current" shape as
/// Entitlements.Domain.Entities.PlanVersionStatus /
/// Entitlements.Application.Commands.TenantPlans.PublishTenantPlan.
/// Deprecated = superseded but existing EntityFieldValue rows captured under
/// it remain valid and readable (the schema stays interpretable for
/// historical values); no longer offered for new value entry. Archived =
/// fully retired, hidden from every picker, historical-read only. Same
/// forward-only, no-skipping-back transition rule as FieldDefinitionStatus.
/// </summary>
public enum FieldVersionStatus
{
    Draft = 0,
    Published = 1,
    Deprecated = 2,
    Archived = 3,
}
