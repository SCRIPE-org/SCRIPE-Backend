using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.Commands;

/// <summary>
/// Create a new tenant-configurable custom field definition attached to a
/// registered entity-type key.
/// </summary>
public sealed record CreateCustomFieldCommand(
    string EntityTypeKey,
    string Key,
    string LabelEn,
    string? LabelAr,
    string? PlaceholderEn,
    string? PlaceholderAr,
    CustomFieldValueType ValueType,
    bool IsRequired,
    string? Options,
    int SortOrder,
    // Explicit override: force this definition to TenantId = null (inherited
    // by every tenant) regardless of the caller's ambient tenant context.
    // The handler independently re-checks IsSuperAdmin before honoring this —
    // never trust it on its own, it arrives from the client. Defaults false
    // so every pre-existing call site (tests included) keeps today's ambient
    // "no tenant context => global" behavior unchanged.
    bool IsGlobal = false
) : ICommand<string>, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "CustomFields.Enabled";
    public string[] CachePrefixesToInvalidate => ["CustomFields:"];
}

/// <summary>
/// Update the display/behaviour metadata of an existing custom field.
/// The entity-type key and machine key are immutable once created.
/// </summary>
public sealed record UpdateCustomFieldCommand(
    string Id,
    string LabelEn,
    string? LabelAr,
    string? PlaceholderEn,
    string? PlaceholderAr,
    bool IsRequired,
    string? Options,
    int SortOrder,
    bool IsActive
) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "CustomFields.Enabled";
    public string[] CachePrefixesToInvalidate => ["CustomFields:"];
}

/// <summary>
/// Delete a custom field definition (soft delete).
/// </summary>
public sealed record DeleteCustomFieldCommand(string Id) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "CustomFields.Enabled";
    public string[] CachePrefixesToInvalidate => ["CustomFields:"];
}
