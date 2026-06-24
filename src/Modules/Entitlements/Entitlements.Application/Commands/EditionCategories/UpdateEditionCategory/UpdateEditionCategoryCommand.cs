using Entitlements.Application.Commands.EditionCategories.UpdateEditionCategory;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Entitlements.Application.Commands.EditionCategories.UpdateEditionCategory;

/// <summary>
/// Command payload record used to execute state changes for update edition category command.
/// Contains fields such as Id, Name, DisplayNameEn, DisplayNameAr.
/// </summary>
public sealed record UpdateEditionCategoryCommand(
    string Id,
    string Name,
    string DisplayNameEn,
    string? DisplayNameAr,
    string? Description,
    int SortOrder
) : ICommand, IInvalidatesCache, IWebhookEmitter
{
    public byte[]? RowVersion { get; set; }

    public string[] CachePrefixesToInvalidate => ["Editions:", "EditionCategories:"];
    public string WebhookEventType => "edition_category.updated";
}
