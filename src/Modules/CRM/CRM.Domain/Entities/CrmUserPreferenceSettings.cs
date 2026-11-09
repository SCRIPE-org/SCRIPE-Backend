using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace CRM.Domain.Entities;

/// <summary>
/// Per-user CRM workspace preference overrides within a tenant (Domain 4: User Workspace Personalization).
/// Allows individual operators or executives to override their personal display/reporting currency
/// (when permitted by tenant AllowUserCurrencyOverride), default board view mode ("Kanban", "Table", "SplitPane"),
/// default pipeline selection, card density ("Comfortable", "Compact"), and notification preferences.
/// </summary>
public class CrmUserPreferenceSettings
    : AuditableEntity<Guid>,
        ITenantAwareEntity,
        IConcurrencyAwareEntity
{
    /// <summary>
    /// Tenant identifier for multi-tenant isolation.
    /// </summary>
    public Guid? TenantId { get; set; }

    /// <summary>
    /// User identifier owning these preference overrides.
    /// </summary>
    public Guid UserId { get; set; }

    /// <summary>
    /// Optional ISO 4217 currency code override for this user (null inherits tenant BaseCurrencyCode).
    /// </summary>
    public string? OverrideCurrencyCode { get; set; }

    /// <summary>
    /// Preferred default opportunities view mode ("Kanban", "Table", or "SplitPane").
    /// </summary>
    public string DefaultDealViewMode { get; set; } = "Kanban";

    /// <summary>
    /// Preferred default pipeline code ("default", "enterprise", "sponsorship").
    /// </summary>
    public string DefaultPipelineCode { get; set; } = "default";

    /// <summary>
    /// Preferred UI card and table density ("Comfortable" or "Compact").
    /// </summary>
    public string CardDensity { get; set; } = "Comfortable";

    /// <summary>
    /// Optional user-level override for automatic currency conversion into effective base currency.
    /// </summary>
    public bool? AutoConvertAmountsOverride { get; set; }

    /// <summary>
    /// Optional user-level override for displaying dual native + converted currency badges.
    /// </summary>
    public bool? ShowDualCurrencyBadgesOverride { get; set; }

    /// <summary>
    /// Whether daily pipeline velocity digest notifications are enabled for this user.
    /// </summary>
    public bool DailyDigestEnabled { get; set; } = true;

    /// <summary>
    /// Whether real-time stage transition notifications are enabled for owned deals.
    /// </summary>
    public bool StageMoveNotificationsEnabled { get; set; } = true;

    /// <summary>
    /// Portable optimistic concurrency token across PostgreSQL, SQL Server, and Oracle.
    /// </summary>
    public byte[]? RowVersion { get; private set; } = Guid.NewGuid().ToByteArray();

    /// <summary>
    /// Advances the optimistic concurrency token on mutation.
    /// </summary>
    public void AdvanceRowVersion() => RowVersion = Guid.NewGuid().ToByteArray();
}
