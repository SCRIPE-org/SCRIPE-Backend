using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Hrms.Application.Commands;

/// <summary>
/// Create a new employmentRecord
/// </summary>
public sealed record CreateEmploymentRecordCommand(
    string StaffMemberId,
    string EmploymentType,
    DateTime StartDate,
    DateTime? EndDate
) : ICommand<string>, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["EmploymentRecords:"];
}

/// <summary>
/// Update an existing employmentRecord
/// </summary>
public sealed record UpdateEmploymentRecordCommand(
    string Id,
    string StaffMemberId,
    string EmploymentType,
    DateTime StartDate,
    DateTime? EndDate
) : ICommand, IInvalidatesCache, IRequireFeature, IHasRestrictableFields, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["EmploymentRecords:"];

    /// <summary>
    /// FLS write-path enforcement key; it must match the canonical <c>employment-records</c>
    /// permission resource used by the server-side restriction map. Known limitation:
    /// <see cref="EndDate"/> is nullable and assigned
    /// unconditionally by <c>UpdateEmploymentRecordCommandHandler</c> (no <c>!= null</c>
    /// guard), so a restricted caller can still send <c>null</c> to silently clear it.
    /// Accepted product-wide trade-off, same as <c>UpdateAdminCommandHandler</c>'s own
    /// patch-safe fields.
    /// </summary>
    public string RestrictableResource => "employment-records";
}

/// <summary>
/// Delete a employmentRecord (soft delete)
/// </summary>
public sealed record DeleteEmploymentRecordCommand(string Id)
    : ICommand,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["EmploymentRecords:"];
}
