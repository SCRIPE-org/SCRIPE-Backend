using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;

namespace Hrms.Application.Commands;

/// <summary>
/// Create a new staffMember
/// </summary>
public sealed record CreateStaffMemberCommand(
string? IdentityUserId,
string FirstName,
string LastName,
string? Email,
string? JobTitle,
bool IsActive
) : ICommand<string>, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["StaffMembers:"];
}

/// <summary>
/// Update an existing staffMember
/// </summary>
public sealed record UpdateStaffMemberCommand(
    string Id,
    string? IdentityUserId,
    string FirstName,
    string LastName,
    string? Email,
    string? JobTitle,
    bool IsActive
) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["StaffMembers:"];
}

/// <summary>
/// Delete a staffMember (soft delete)
/// </summary>
public sealed record DeleteStaffMemberCommand(string Id) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["StaffMembers:"];
}
