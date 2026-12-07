namespace Core.Domain.RowLevelSecurity;

/// <summary>
/// Enumerates the audited, explicitly permitted reasons for activating a Row-Level Security elevation scope.
/// </summary>
public enum RlsElevationReason
{
    /// <summary>
    /// No elevation is active; standard fail-closed tenant isolation applies.
    /// </summary>
    None = 0,

    /// <summary>
    /// Startup or development database seeding executing within <c>SeedingScope</c>.
    /// </summary>
    SystemSeeder = 1,

    /// <summary>
    /// Pre-authentication identity, domain, OIDC/SAML, PAT, API-key, or guest token resolution.
    /// </summary>
    PreAuthLookup = 2,

    /// <summary>
    /// External payment or integration webhook ingress prior to tenant resolution.
    /// </summary>
    WebhookIngress = 3,

    /// <summary>
    /// Scheduled or queued background worker operating across tenants.
    /// </summary>
    BackgroundJob = 4,

    /// <summary>
    /// Authorized platform administrator cross-tenant operation (for example, admin transfer or global listing).
    /// </summary>
    PlatformCrossTenant = 5,

    /// <summary>
    /// Read-only hierarchical tenant query spanning a parent tenant and its verified descendant tenants.
    /// </summary>
    HierarchyRead = 6,

    /// <summary>
    /// Authenticated actor reading or updating their own sovereign identity record across tenant drill-down contexts.
    /// </summary>
    SovereignSelfAccount = 7,

    /// <summary>
    /// Authorized bulk data import or export executing under an audited data-exchange pipeline.
    /// </summary>
    DataExchange = 8,

    /// <summary>
    /// Privacy and Data Subject Request (DSR) orchestration spanning modules for an authorized compliance request.
    /// </summary>
    ComplianceDsr = 9,

    /// <summary>
    /// Startup diagnostics, role verification, or health check probe.
    /// </summary>
    HealthCheck = 10,

    /// <summary>
    /// Automated test fixture setup or verification.
    /// </summary>
    TestFixture = 11,

    /// <summary>
    /// Deferred or out-of-band audit log persistence executing with explicitly preserved tenant context.
    /// </summary>
    AuditWrite = 12,

    /// <summary>
    /// Request-pipeline identity, membership, operational-scope grant, permission cache,
    /// or parent-tenant security policy resolution.
    /// </summary>
    IdentityResolution = 13,
}
