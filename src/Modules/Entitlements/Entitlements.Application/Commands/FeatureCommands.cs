using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Entitlements.Application.Commands;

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
    public string[] CachePrefixesToInvalidate => ["Features:"];
    public string WebhookEventType => "feature.updated";
}

/// <summary>
/// Delete a feature (soft delete)
/// </summary>
public sealed record DeleteFeatureCommand(string Id) : ICommand, IInvalidatesCache, IWebhookEmitter
{
    public string[] CachePrefixesToInvalidate => ["Features:"];
    public string WebhookEventType => "feature.deleted";
}
