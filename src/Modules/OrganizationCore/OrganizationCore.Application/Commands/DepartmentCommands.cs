using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace OrganizationCore.Application.Commands;

/// <summary>
/// Create a new department
/// </summary>
public sealed record CreateDepartmentCommand(
    string Name,
    string BranchId,
    string? ParentDepartmentId,
    string? Code = null,
    string? NameEn = null,
    string? NameAr = null,
    string? Description = null,
    bool IsActive = true
) : ICommand<string>, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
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
    string? ParentDepartmentId,
    string? Code = null,
    string? NameEn = null,
    string? NameAr = null,
    string? Description = null,
    bool? IsActive = null
) : ICommand, IInvalidatesCache, IRequireFeature, IHasRestrictableFields, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
    public string RequiredFeatureName => "OrganizationCore.Enabled";
    public string[] CachePrefixesToInvalidate => ["Departments:"];

    /// <summary>
    /// FLS write-path enforcement resource key -- matches the "departments" key
    /// <c>RestrictedFieldsAuthorizationFilter</c> derives from <c>DepartmentsController</c>.
    /// Guards <c>Name</c>. <see cref="ParentDepartmentId"/> is a structural tree-composition FK,
    /// not a restrictable business field, so it is intentionally out of scope here.
    /// </summary>
    public string RestrictableResource => "departments";
}

/// <summary>
/// Activate or deactivate a department
/// </summary>
public sealed record SetDepartmentStatusCommand(string Id, bool IsActive)
    : ICommand,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "OrganizationCore.Enabled";
    public string[] CachePrefixesToInvalidate => ["Departments:"];
}

/// <summary>
/// Delete a department (soft delete)
/// </summary>
public sealed record DeleteDepartmentCommand(string Id)
    : ICommand,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "OrganizationCore.Enabled";
    public string[] CachePrefixesToInvalidate => ["Departments:"];
}
