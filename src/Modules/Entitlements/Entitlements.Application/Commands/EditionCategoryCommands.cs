using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Entitlements.Application.Commands;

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

/// <summary>
/// Command to update an existing edition category.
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
    public string[] CachePrefixesToInvalidate => ["Editions:", "EditionCategories:"];
    public string WebhookEventType => "edition_category.updated";
}

/// <summary>
/// Command to delete an edition category (soft delete).
/// </summary>
public sealed record DeleteEditionCategoryCommand(string Id) : ICommand, IInvalidatesCache, IWebhookEmitter
{
    public string[] CachePrefixesToInvalidate => ["Editions:", "EditionCategories:"];
    public string WebhookEventType => "edition_category.deleted";
}
