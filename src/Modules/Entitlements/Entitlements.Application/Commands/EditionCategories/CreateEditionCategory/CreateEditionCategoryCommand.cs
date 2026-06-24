using Entitlements.Application.Commands.EditionCategories.CreateEditionCategory;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Entitlements.Application.Commands.EditionCategories.CreateEditionCategory;

/// <summary>
/// Command payload record used to execute state changes for create edition category command.
/// Contains fields such as Name, DisplayNameEn, DisplayNameAr, Description.
/// </summary>
public sealed record CreateEditionCategoryCommand(
    string Name,
    string DisplayNameEn,
    string? DisplayNameAr,
    string? Description,
    int SortOrder
) : ICommand<string>, IInvalidatesCache, IWebhookEmitter
{
    public string[] CachePrefixesToInvalidate => ["Editions:", "EditionCategories:"];
    public string WebhookEventType => "edition_category.created";
}
