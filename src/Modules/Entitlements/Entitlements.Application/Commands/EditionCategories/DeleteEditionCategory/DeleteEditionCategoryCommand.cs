using Entitlements.Application.Commands.EditionCategories.DeleteEditionCategory;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Entitlements.Application.Commands.EditionCategories.DeleteEditionCategory;

/// <summary>
/// Command to delete an edition category (soft delete).
/// </summary>
public sealed record DeleteEditionCategoryCommand(string Id) : ICommand, IInvalidatesCache, IWebhookEmitter
{
    public string[] CachePrefixesToInvalidate => ["Editions:", "EditionCategories:"];
    public string WebhookEventType => "edition_category.deleted";
}
