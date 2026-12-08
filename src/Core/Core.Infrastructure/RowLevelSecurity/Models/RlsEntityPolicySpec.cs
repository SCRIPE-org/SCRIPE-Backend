using Core.Domain.RowLevelSecurity;

namespace Core.Infrastructure.RowLevelSecurity;

/// <summary>
/// Declarative Row-Level Security classification record for an EF Core mapped entity.
/// </summary>
/// <param name="EntityClrName">Simple CLR type name of the entity (without namespace or generic arity suffix).</param>
/// <param name="ModuleName">Canonical SCRIPE module owning the entity (or <c>*</c> for shared per-DbContext infrastructure entities).</param>
/// <param name="Tier">Assigned <see cref="RlsTableTier"/> classification.</param>
/// <param name="TenantIdColumnClrName">CLR property name carrying the tenant identifier (typically <c>TenantId</c>), or <c>null</c> when none exists.</param>
/// <param name="GlobalFlagClrName">Optional boolean CLR property name gating inherited global reads (for example, <c>IsGloballyAvailable</c> on <c>CustomField</c>).</param>
/// <param name="AllowSovereignHomeTenant">True when authenticated sovereign accounts may also read/update rows matching <c>home_tenant_id</c> during cross-tenant drill-down.</param>
/// <param name="ParentTableEntityClrName">Direct parent entity CLR name for <see cref="RlsTableTier.ChildParentScoped"/> tables.</param>
/// <param name="ForeignKeyClrName">Foreign key CLR property name on the child entity pointing to <paramref name="ParentTableEntityClrName"/>.</param>
/// <param name="ParentKeyClrName">Referenced key CLR property name on <paramref name="ParentTableEntityClrName"/> (default <c>Id</c>).</param>
/// <param name="PlatformEmptyGuidScoped">True for platform infrastructure tables that represent platform scope using <see cref="Guid.Empty"/> instead of <c>NULL</c>.</param>
/// <param name="AdditionalParentHops">Optional subsequent hops when the immediate parent does not carry <c>TenantId</c> directly (for example, <c>AppSubmission -&gt; AppListing -&gt; DeveloperProfile</c>).</param>
/// <param name="SecondaryParent">Optional alternative parent hop for dual-owner identity child tables (for example, <c>ExternalLogin</c> belonging to either <c>Admin</c> or <c>User</c>).</param>
/// <param name="AllowPlatformScope">True when platform-scoped operators without drill-down may access child rows (for example, marketplace review moderation).</param>
/// <param name="Notes">Optional architectural rationale or audit note.</param>
/// <param name="InheritParentGlobalRead">For <see cref="RlsTableTier.ChildParentScoped"/> tables whose parent allows global/published reads, controls whether the child inherits read visibility on global/published parent rows (default <c>true</c>; set <c>false</c> for private child records such as <c>RetentionExecution</c>, <c>AppSubmission</c>, and <c>AppReviewTask</c>).</param>
/// <param name="PublicReadFlagClrName">Optional CLR property name enabling public/storefront read visibility regardless of owning tenant (for example, <c>IsPublished</c> on <c>AppListing</c> or <c>Status</c> on <c>PluginDefinition</c>).</param>
/// <param name="PublicReadIntValue">When <paramref name="PublicReadFlagClrName"/> is an integer/enum column rather than boolean, the exact integer value permitting public read (for example, <c>4</c> for <c>PluginStatus.Published</c>).</param>
public sealed record RlsEntityPolicySpec(
    string EntityClrName,
    string ModuleName,
    RlsTableTier Tier,
    string? TenantIdColumnClrName = "TenantId",
    string? GlobalFlagClrName = null,
    bool AllowSovereignHomeTenant = false,
    string? ParentTableEntityClrName = null,
    string? ForeignKeyClrName = null,
    string? ParentKeyClrName = null,
    bool PlatformEmptyGuidScoped = false,
    IReadOnlyList<RlsParentHopSpec>? AdditionalParentHops = null,
    RlsParentHopSpec? SecondaryParent = null,
    bool AllowPlatformScope = false,
    string? Notes = null,
    bool InheritParentGlobalRead = true,
    string? PublicReadFlagClrName = null,
    int? PublicReadIntValue = null
);
