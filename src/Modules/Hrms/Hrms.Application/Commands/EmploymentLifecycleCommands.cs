using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Hrms.Application.Commands;

/// <summary>
/// Transfer an employee to a new home branch and/or departments.
/// </summary>
public sealed record TransferEmployeeCommand(
    string StaffMemberId,
    string NewHomeBranchId,
    string? NewPrimaryDepartmentId,
    IReadOnlyList<string>? NewAdditionalDepartmentIds,
    DateTime EffectiveDate,
    string? Reason = null,
    string? Notes = null
) : ICommand, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["StaffMembers:"];
}

/// <summary>
/// Change an employee's job definition, grade, or title (including promotions).
/// </summary>
public sealed record ChangeEmployeeJobCommand(
    string StaffMemberId,
    string? NewJobDefinitionId,
    string? NewJobGradeId,
    string? NewJobTitle,
    DateTime EffectiveDate,
    bool IsPromotion = false,
    string? Reason = null,
    string? Notes = null
) : ICommand, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["StaffMembers:"];
}

/// <summary>
/// Change an employee's direct manager.
/// </summary>
public sealed record ChangeEmployeeManagerCommand(
    string StaffMemberId,
    string? NewDirectManagerId,
    DateTime EffectiveDate,
    string? Reason = null,
    string? Notes = null
) : ICommand, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["StaffMembers:"];
}

/// <summary>
/// Record a probation period evaluation (Passed, Extended, Failed).
/// </summary>
public sealed record EvaluateProbationCommand(
    string StaffMemberId,
    string Outcome,
    DateTime? NewProbationEndDate = null,
    string? Notes = null
) : ICommand, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["StaffMembers:"];
}

/// <summary>
/// Terminate employment under HR control with structured reason and end date.
/// </summary>
public sealed record TerminateEmploymentCommand(
    string StaffMemberId,
    DateTime EndDate,
    string TerminationReason,
    string? TerminationNotes = null
) : ICommand, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["StaffMembers:"];
}
