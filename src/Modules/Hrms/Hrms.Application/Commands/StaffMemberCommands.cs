using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using Hrms.Domain.Enums;

namespace Hrms.Application.Commands;

/// <summary>
/// Create a new staffMember
/// </summary>
public sealed record CreateStaffMemberCommand(
    string? IdentityUserId,
    string? FirstName,
    string? LastName,
    string? Email,
    string? Phone = null,
    string? JobTitle = null,
    string? EmployeeCode = null,
    DateTime? HireDate = null,
    string? HomeBranchId = null,
    string? PrimaryDepartmentId = null,
    List<string>? AdditionalDepartmentIds = null,
    string? JobDefinitionId = null,
    string? JobGradeId = null,
    string? DirectManagerId = null,
    bool IsActive = true,
    DateTime? ProbationStartDate = null,
    DateTime? ProbationEndDate = null,
    string? FullName = null,
    WorkerCategory? WorkerCategory = null,
    string? TradeSpecialty = null,
    string? SubcontractorName = null,
    string? SubcontractReference = null,
    bool? IsSubjectToSocialInsurance = null
) : ICommand<string>, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["StaffMembers:"];
}

/// <summary>
/// Update an existing staffMember
/// </summary>
public sealed record UpdateStaffMemberCommand(
    string Id,
    string? IdentityUserId,
    string? FirstName,
    string? LastName,
    string? Email,
    string? Phone = null,
    string? JobTitle = null,
    string? EmployeeCode = null,
    DateTime? HireDate = null,
    string? HomeBranchId = null,
    string? PrimaryDepartmentId = null,
    List<string>? AdditionalDepartmentIds = null,
    string? JobDefinitionId = null,
    string? JobGradeId = null,
    string? DirectManagerId = null,
    bool? IsActive = null,
    string? FullName = null,
    string? Status = null,
    IReadOnlyList<string>? ClearFields = null,
    IReadOnlySet<string>? ProvidedFields = null
) : ICommand, IInvalidatesCache, IRequireFeature, IHasRestrictableFields, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["StaffMembers:"];

    /// <summary>
    /// FLS write-path enforcement key; it must match the canonical <c>staff-members</c>
    /// permission resource used by the server-side restriction map.
    /// Accepted limitation: <see cref="UpdateStaffMemberCommandHandler"/> assigns
    /// <see cref="Email"/> and <see cref="JobTitle"/> unconditionally (no <c>!= null</c>
    /// guard), so a caller restricted from either field can still send <c>null</c> to
    /// silently clear it -- the same patch-safety trade-off <c>UpdateAdminCommand</c>
    /// documents for its own restricted fields.
    /// </summary>
    public string RestrictableResource => "staff-members";
}

/// <summary>
/// Delete a staffMember (soft delete)
/// </summary>
public sealed record DeleteStaffMemberCommand(string Id)
    : ICommand,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["StaffMembers:"];
}
