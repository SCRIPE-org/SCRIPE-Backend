using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CustomFields.Application.DTOs;

namespace CustomFields.Application.Queries;

/// <summary>
/// List every field group for one entity type, ordered for display (Wave 5 row 5.2).
/// </summary>
public sealed record GetFieldGroupsQuery(string EntityTypeKey)
    : IQuery<Result<IReadOnlyList<FieldGroupResponse>>>,
        IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "CustomFields.Enabled";
}
