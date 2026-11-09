using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Entitlements.Application.Commands.EditionCategories.DeleteEditionCategory;

namespace Entitlements.Application.Commands.EditionCategories.DeleteEditionCategory;

/// <summary>
/// Command payload record used to execute state changes for delete edition category command.
/// Contains fields such as Id, WebhookEventType.
/// </summary>
public sealed record DeleteEditionCategoryCommand(string Id)
    : ICommand,
        IInvalidatesCache,
        IWebhookEmitter,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["Editions:", "EditionCategories:"];
    public string WebhookEventType => "edition_category.deleted";
}
