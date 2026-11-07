namespace Identity.Domain.Enums;

/// <summary>
/// Generic operational hierarchy target represented by an Identity-owned scope grant.
/// Target IDs are deliberately scalar references; no cross-module foreign key is created.
/// </summary>
public enum OperationalScopeTargetKind
{
    Site = 0,
    Facility = 1,
    Resource = 2,
    TenantContext = 3,
}
