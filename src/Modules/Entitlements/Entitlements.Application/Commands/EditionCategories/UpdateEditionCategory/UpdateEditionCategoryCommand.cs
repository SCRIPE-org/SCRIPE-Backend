using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Entitlements.Application.Commands.EditionCategories.UpdateEditionCategory;

namespace Entitlements.Application.Commands.EditionCategories.UpdateEditionCategory;

/// <summary>
/// Command payload record used to execute state changes for update edition category command.
/// Contains fields such as Id, Name, DisplayNameEn, DisplayNameAr.
/// </summary>
/// <remarks>
/// FLS write-path Tier 2: implements <see cref="IHasRestrictableFields"/> for resource
/// "editioncategories" -- <c>Name</c>/<c>DisplayNameEn</c> are mandatory (always non-default, so
/// the precise check degenerates to "reject once restricted", same effect as blanket but
/// precise). <c>DisplayNameAr</c> and <c>Description</c> are nullable and assigned unconditionally
/// by <c>UpdateEditionCategoryCommandHandler</c> (no <c>!= null</c> guard) -- an omitted
/// (null) restricted value therefore still clears the persisted field once any OTHER field on
/// this command is legitimately updated. Accepted limitation, same trade-off already shipped on
/// <c>UpdateAdminCommandHandler</c> and Wave 1's PartyKernel/Hrms commands; not a bug to fix here.
/// </remarks>
/// <summary>
/// Represents the UpdateEditionCategoryCommand type.
/// </summary>
public sealed record UpdateEditionCategoryCommand(
    string Id,
    string Name,
    string DisplayNameEn,
    string? DisplayNameAr,
    string? Description,
    int SortOrder
) : ICommand, IInvalidatesCache, IWebhookEmitter, IHasRestrictableFields, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public byte[]? RowVersion { get; set; }

    public string[] CachePrefixesToInvalidate => ["Editions:", "EditionCategories:"];
    public string WebhookEventType => "edition_category.updated";
    public string RestrictableResource => "editioncategories";
}
