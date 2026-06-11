using Entitlements.Application.Commands.Features.DeleteFeature;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Entitlements.Application.Commands.Features.DeleteFeature;

/// <summary>
/// Delete a feature (soft delete)
/// </summary>
public sealed record DeleteFeatureCommand(string Id) : ICommand, IInvalidatesCache, IWebhookEmitter
{
    public string[] CachePrefixesToInvalidate => ["Features:"];
    public string WebhookEventType => "feature.deleted";
}
