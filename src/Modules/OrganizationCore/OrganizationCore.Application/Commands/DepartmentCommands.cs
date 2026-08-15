using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;

namespace OrganizationCore.Application.Commands;

/// <summary>
/// Create a new department
/// </summary>
public sealed record CreateDepartmentCommand(
string Name,
string BranchId,
string? ParentDepartmentId
) : ICommand<string>, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "OrganizationCore.Enabled";
    public string[] CachePrefixesToInvalidate => ["Departments:"];
}

/// <summary>
/// Update an existing department
/// </summary>
public sealed record UpdateDepartmentCommand(
    string Id,
    string Name,
    string BranchId,
    string? ParentDepartmentId
) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "OrganizationCore.Enabled";
    public string[] CachePrefixesToInvalidate => ["Departments:"];
}

/// <summary>
/// Delete a department (soft delete)
/// </summary>
public sealed record DeleteDepartmentCommand(string Id) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "OrganizationCore.Enabled";
    public string[] CachePrefixesToInvalidate => ["Departments:"];
}
