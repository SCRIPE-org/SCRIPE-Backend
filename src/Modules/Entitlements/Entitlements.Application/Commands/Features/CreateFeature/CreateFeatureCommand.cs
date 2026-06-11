using Entitlements.Application.Commands.Features.CreateFeature;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Core.Application.Common;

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
) : ICommand<string>, IInvalidatesCache, IWebhookEmitter
{
    public string[] CachePrefixesToInvalidate => ["Features:"];
    public string WebhookEventType => "feature.created";
}
