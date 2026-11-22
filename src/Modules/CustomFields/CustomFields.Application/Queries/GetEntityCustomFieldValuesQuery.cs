using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CustomFields.Application.DTOs;

namespace CustomFields.Application.Queries;

/// <summary>
/// Get the active custom-field definitions for an entity type, optionally merged
/// with one owner record's stored values. OwnerId null = definitions-only shape
/// for a not-yet-created record's create form; OwnerId set = merged shape for an
/// edit form, and requires the record to exist in the caller's tenant.
/// </summary>
public sealed record GetEntityCustomFieldValuesQuery(string EntityTypeKey, string? OwnerId)
    : IQuery<Result<IReadOnlyList<EntityCustomFieldValueResponse>>>,
        IRequireFeature
{
    public string RequiredFeatureName => "CustomFields.Enabled";
}
