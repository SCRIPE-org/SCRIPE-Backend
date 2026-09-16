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
    /// FLS write-path enforcement resource key -- matches the "staffassignments" key
    /// <c>RestrictedFieldsAuthorizationFilter</c> derives from the controller name.
    /// </summary>
    public string RestrictableResource => "staffassignments";
}

/// <summary>
/// Delete a staffAssignment (soft delete)
/// </summary>
public sealed record DeleteStaffAssignmentCommand(string Id) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["StaffAssignments:"];
}
