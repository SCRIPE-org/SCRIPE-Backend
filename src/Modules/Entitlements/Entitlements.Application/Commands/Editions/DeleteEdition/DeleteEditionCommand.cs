using Entitlements.Application.Commands.Editions.DeleteEdition;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Entitlements.Application.Commands.Editions.DeleteEdition;

/// <summary>Delete an edition (soft delete).</summary>
/// <summary>
/// Represents the DeleteEditionCommand type.
/// </summary>
public sealed record DeleteEditionCommand(string Id) : ICommand, IInvalidatesCache, IWebhookEmitter, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["Editions:"];
    public string WebhookEventType => "edition.deleted";
}
