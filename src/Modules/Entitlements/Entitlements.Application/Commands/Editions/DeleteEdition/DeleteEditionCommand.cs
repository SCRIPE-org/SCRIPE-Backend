using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Editions.DeleteEdition;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Commands.Editions.DeleteEdition;

/// <summary>Delete an edition (soft delete).</summary>
/// <summary>
/// Represents the DeleteEditionCommand type.
/// </summary>
public sealed record DeleteEditionCommand(string Id)
    : ICommand,
        IInvalidatesCache,
        IWebhookEmitter,
        IIdempotentCommand,
        IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission => "editions.delete";

    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["Editions:"];
    public string WebhookEventType => "edition.deleted";
}
