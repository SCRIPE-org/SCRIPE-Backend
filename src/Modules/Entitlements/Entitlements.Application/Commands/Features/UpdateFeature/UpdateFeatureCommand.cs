using Entitlements.Application.Commands.Features.UpdateFeature;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Entitlements.Application.Commands.Features.UpdateFeature;

/// <summary>
/// Update an existing feature
/// </summary>
public sealed record UpdateFeatureCommand(
    string Id,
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
) : ICommand, IInvalidatesCache, IWebhookEmitter
{
    public byte[]? RowVersion { get; set; }

    public string[] CachePrefixesToInvalidate => ["Features:"];
    public string WebhookEventType => "feature.updated";
}
