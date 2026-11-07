using Entitlements.Application.Commands.Editions.UpdateEdition;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Entitlements.Application.Commands.Editions.UpdateEdition;

/// <summary>Update an existing edition's metadata.</summary>
/// <remarks>
/// FLS write-path Tier 2 (<c>SCRIPE_FieldLevelSecurity_Tier2_Rollout_Plan_2026-08-27.md</c>):
/// implements <see cref="IBlanketRestrictedWrite"/> rather than the precise per-property
/// <see cref="IHasRestrictableFields"/> check, even though <c>Name</c>/<c>DisplayNameEn</c>/
/// <c>DisplayNameAr</c>/<c>Description</c>/<c>Tagline</c> are plain named properties -- because
/// <see cref="Entitlements.Application.Commands.Editions.UpdateEdition.UpdateEditionCommandHandler"/>
/// assigns all five unconditionally on every call (<c>edition.Name = request.Name;</c> etc, no
/// <c>!= null</c> guard at all). There is no "leave unchanged" signal for these five today, so a
/// precise per-property check would let a legitimate no-op resend of an unchanged restricted
/// value get rejected as a false positive, AND would let an omitted (null) restricted value slip
/// through the check only to have the handler clear it to null anyway -- a real bypass, not just
/// an inconvenience. Converting to precise enforcement is a follow-up once/if the handler itself
/// is converted to real patch semantics (adding <c>!= null</c> guards is a live-API behavior
/// change to existing callers who rely on sending null to mean "clear this field" -- out of scope
/// for this security pass). All other fields on this command (RecommendationLabels,
/// FallbackEditionId, OverflowPolicy, EditionCategoryId, Allow*/Trial*/GracePeriodDays/
/// MaxActiveSubscriptions/TierLevel, ConnectCommissionRate, IsSelfServiceEnabled,
/// IsContactSalesOnly) are already properly HasValue/!=null gated, but Blanket applies to the
/// whole resource regardless, so this doesn't change their behavior.
/// </remarks>
/// <summary>
/// Represents the UpdateEditionCommand type.
/// </summary>
public sealed record UpdateEditionCommand(
    string Id,
    string Name,
    string? DisplayNameEn,
    string? DisplayNameAr,
    string? Description,
    string? Tagline,
    string? RecommendationLabels,
    string? FallbackEditionId,
    string? OverflowPolicy,
    // â”€â”€ Category â”€â”€
    string? EditionCategoryId = null,
    // â”€â”€ Billing Controls â”€â”€
    bool? AllowMonthly = null,
    bool? AllowYearly = null,
    bool? AllowLifetime = null,
    bool? AllowTrial = null,
    int? TrialDurationDays = null,
    bool? TrialIsFree = null,
    int? TrialDiscountPercent = null,
    int? GracePeriodDays = null,
    int? MaxActiveSubscriptions = null,
    int? TierLevel = null,
    // â”€â”€ Stripe Connect per-edition commission override â”€â”€
    decimal? ConnectCommissionRate = null,
    // â”€â”€ Self-Service Controls â”€â”€
    bool? IsSelfServiceEnabled = null,
    bool? IsContactSalesOnly = null
) : ICommand, IInvalidatesCache, IWebhookEmitter, IBlanketRestrictedWrite, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public byte[]? RowVersion { get; set; }

    public string[] CachePrefixesToInvalidate => ["Editions:"];
    public string WebhookEventType => "edition.updated";
    public string RestrictableResource => "editions";
}
