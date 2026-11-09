using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Hrms.Application.Commands;

/// <summary>
/// Create a new staffCompetency
/// </summary>
public sealed record CreateStaffCompetencyCommand(
    string StaffMemberId,
    string CompetencyName,
    string Level
) : ICommand<string>, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["StaffCompetencies:"];
}

/// <summary>
/// Update an existing staffCompetency
/// </summary>
public sealed record UpdateStaffCompetencyCommand(
    string Id,
    string StaffMemberId,
    string CompetencyName,
    string Level
) : ICommand, IInvalidatesCache, IRequireFeature, IHasRestrictableFields, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["StaffCompetencies:"];

    /// <summary>
    /// FLS write-path enforcement key; it must match the canonical <c>staff-competencies</c>
    /// permission resource used by the server-side restriction map.
    /// </summary>
    public string RestrictableResource => "staff-competencies";
}

/// <summary>
/// Delete a staffCompetency (soft delete)
/// </summary>
public sealed record DeleteStaffCompetencyCommand(string Id)
    : ICommand,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["StaffCompetencies:"];
}
