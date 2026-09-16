using Core.Application.Common;
using Core.Application.Abstractions;
using AstraFlow.Mediator;
using CustomFields.Application.DTOs;

namespace CustomFields.Application.Queries;

/// <summary>
/// List every field group for one entity type, ordered for display (Wave 5 row 5.2).
/// </summary>
public sealed record GetFieldGroupsQuery(string EntityTypeKey)
    : IQuery<Result<IReadOnlyList<FieldGroupResponse>>>;
