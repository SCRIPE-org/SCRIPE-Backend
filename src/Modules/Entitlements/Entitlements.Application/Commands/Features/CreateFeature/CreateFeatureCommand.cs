using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Entitlements.Application.Commands.Features.CreateFeature;

namespace Entitlements.Application.Commands.Features.CreateFeature;

/// <summary>
/// Create a new feature
/// </summary>
public sealed record CreateFeatureCommand(
    string Name,
    string ValueType,
    string DefaultValue,
    string Module,
    string? Description,
    string? DisplayNameEn,
    string? DisplayNameAr,
    string? Category,
    int SortOrder,
    bool IsMarketingOnly,
    bool IsVisibleInUI
) : ICommand<string>, IInvalidatesCache, IWebhookEmitter, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["Features:"];
    public string WebhookEventType => "feature.created";
}
