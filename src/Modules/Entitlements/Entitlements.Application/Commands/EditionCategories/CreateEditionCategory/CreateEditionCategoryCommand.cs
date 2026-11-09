using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Entitlements.Application.Commands.EditionCategories.CreateEditionCategory;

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
) : ICommand<string>, IInvalidatesCache, IWebhookEmitter, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["Editions:", "EditionCategories:"];
    public string WebhookEventType => "edition_category.created";
}
