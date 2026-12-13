using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CustomFields.Application.DTOs;

namespace CustomFields.Application.Queries;

/// <summary>
/// What one custom-field definition is carrying, and what deleting it would cost
/// (Wave 6 row 6.3).
///
/// <para>
/// Not <c>ICacheable</c>: the counts change on every value save, and a stale count is exactly the
/// input an admin must not be given before confirming a destructive delete.
/// </para>
/// </summary>
/// <param name="Id">The custom field's encrypted id.</param>
/// <summary>
/// Represents the GetFieldUsageQuery type.
/// </summary>
public sealed record GetFieldUsageQuery(string Id)
    : IQuery<Result<FieldUsageResponse>>,
        IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "CustomFields.Enabled";
}
