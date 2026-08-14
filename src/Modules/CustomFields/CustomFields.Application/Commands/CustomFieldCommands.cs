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
    int SortOrder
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
