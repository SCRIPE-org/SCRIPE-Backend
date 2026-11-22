using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Entitlements.Application.Commands.Features.DeleteFeature;

namespace Entitlements.Application.Commands.Features.DeleteFeature;

/// <summary>
/// Delete a feature (soft delete)
/// </summary>
public sealed record DeleteFeatureCommand(string Id)
    : ICommand,
        IInvalidatesCache,
        IWebhookEmitter,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["Features:"];
    public string WebhookEventType => "feature.deleted";
}
