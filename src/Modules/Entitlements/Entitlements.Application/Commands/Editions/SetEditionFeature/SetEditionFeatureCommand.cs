using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Editions.SetEditionFeature;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Commands.Editions.SetEditionFeature;

/// <summary>Set a feature value on an edition (add or update), with optional display label and highlight overrides.</summary>
/// <remarks>
/// FLS write-path Tier 2: implements <see cref="IBlanketRestrictedWrite"/> for the shared
/// "editions" resource. Decided (not structurally forced) after reading
/// <see cref="Entitlements.Domain.Interfaces.IEditionRepository.UpsertFeatureValueAsync"/> in
/// full: its update branch treats these four optional properties INCONSISTENTLY.
/// <c>IsHighlight</c>/<c>HighlightOrder</c> have a real skip-on-null signal
/// (<c>isHighlight ?? ef.IsHighlight</c> / <c>highlightOrder ?? ef.HighlightOrder</c> --
/// omission genuinely leaves the persisted value untouched), which alone would support the
/// precise <see cref="IHasRestrictableFields"/> check. But <c>DisplayLabelEn</c>/
/// <c>DisplayLabelAr</c> have NO skip path -- they are written via
/// <c>SetProperty(p =&gt; p.DisplayLabelEn, displayLabelEn)</c> unconditionally on every call,
/// same "no leave-unchanged option" shape as <c>UpdateEditionCommand</c>'s problem fields. A
/// command implements one marker for its whole shape, and mixing precise-safe with
/// precise-unsafe candidates on one command would let an omitted (null), restricted
/// DisplayLabelEn/DisplayLabelAr slip past the per-property check only to be unconditionally
/// cleared by the repository anyway -- a real bypass. Blanket is the safe choice for the whole
/// command as a result.
/// </remarks>
/// <summary>
/// Represents the SetEditionFeatureCommand type.
/// </summary>
public sealed record SetEditionFeatureCommand(
    string EditionId,
    string FeatureId,
    string Value,
    string? DisplayLabelEn = null,
    string? DisplayLabelAr = null,
    bool? IsHighlight = null,
    int? HighlightOrder = null
)
    : ICommand,
        IInvalidatesCache,
        IWebhookEmitter,
        IBlanketRestrictedWrite,
        IIdempotentCommand,
        IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission => "editions.update";

    public byte[]? RowVersion { get; set; }
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["Editions:", "Features:"];
    public string WebhookEventType => "edition.feature_changed";
    public string RestrictableResource => "editions";
}
