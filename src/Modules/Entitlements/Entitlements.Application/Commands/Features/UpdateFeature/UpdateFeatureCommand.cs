using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Entitlements.Application.Commands.Features.UpdateFeature;

namespace Entitlements.Application.Commands.Features.UpdateFeature;

/// <summary>
/// Update an existing feature
/// </summary>
/// <remarks>
/// FLS write-path Tier 2: implements <see cref="IHasRestrictableFields"/> for resource
/// "features". <c>Description</c>, <c>DisplayNameEn</c>, and <c>DisplayNameAr</c> are nullable
/// and assigned unconditionally by <c>UpdateFeatureCommandHandler</c> (no <c>!= null</c> guard)
/// -- an omitted (null) restricted value therefore still clears the persisted field once any
/// OTHER field on this command is legitimately updated. Accepted limitation, same trade-off
/// already shipped on <c>UpdateAdminCommandHandler</c> and Wave 1's PartyKernel/Hrms commands;
/// not a bug to fix here.
/// </remarks>
/// <summary>
/// Represents the UpdateFeatureCommand type.
/// </summary>
public sealed record UpdateFeatureCommand(
    string Id,
    string Name,
    string ValueType,
    string DefaultValue,
    string Module,
    string? Description,
    string? DisplayNameEn,
    string? DisplayNameAr,
    string? Category,
    int SortOrder,
    bool IsMarketingOnly,
    bool IsVisibleInUI
) : ICommand, IInvalidatesCache, IWebhookEmitter, IHasRestrictableFields, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public byte[]? RowVersion { get; set; }

    public string[] CachePrefixesToInvalidate => ["Features:"];
    public string WebhookEventType => "feature.updated";
    public string RestrictableResource => "features";
}
