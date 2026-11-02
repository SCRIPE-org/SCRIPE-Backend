using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;

namespace Hrms.Application.Commands;

/// <summary>
/// Create a new staffAssignment
/// </summary>
public sealed record CreateStaffAssignmentCommand(
string StaffMemberId,
string OrganizationUnitId,
string AssignmentType,
DateTime ValidFrom,
DateTime? ValidTo
) : ICommand<string>, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["StaffAssignments:"];
}

/// <summary>
/// Update an existing staffAssignment
/// </summary>
public sealed record UpdateStaffAssignmentCommand(
    string Id,
    string StaffMemberId,
    string OrganizationUnitId,
    string AssignmentType,
    DateTime ValidFrom,
    DateTime? ValidTo
) : ICommand, IInvalidatesCache, IRequireFeature, IHasRestrictableFields
{
    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["StaffAssignments:"];

    /// <summary>
    /// FLS write-path enforcement key; it must match the canonical <c>staff-assignments</c>
    /// permission resource used by the server-side restriction map.
    /// </summary>
    public string RestrictableResource => "staff-assignments";
}

/// <summary>
/// Delete a staffAssignment (soft delete)
/// </summary>
public sealed record DeleteStaffAssignmentCommand(string Id) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["StaffAssignments:"];
}
