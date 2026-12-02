using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CustomFields.Application.DTOs;

namespace CustomFields.Application.Queries;

/// <summary>
/// Get the active custom-field definitions for an entity type (as column
/// headers) plus every requested owner's stored values -- backs a table's
/// dynamic custom-field columns for one page of rows in a single round trip,
/// instead of GetEntityCustomFieldValuesQuery's one-owner-at-a-time shape
/// called once per row (N+1).
/// </summary>
public sealed record GetBulkEntityCustomFieldValuesQuery(
    string EntityTypeKey,
    IReadOnlyList<string> OwnerIds
) : IQuery<Result<BulkEntityCustomFieldValuesResponse>>, IRequireFeature
{
    public string RequiredFeatureName => "CustomFields.Enabled";
}
