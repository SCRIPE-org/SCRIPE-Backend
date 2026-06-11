using Entitlements.Application.Commands.EditionCategories.CreateEditionCategory;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Entitlements.Application.Commands.EditionCategories.CreateEditionCategory;

/// <summary>
/// Command to create a new edition category.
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
