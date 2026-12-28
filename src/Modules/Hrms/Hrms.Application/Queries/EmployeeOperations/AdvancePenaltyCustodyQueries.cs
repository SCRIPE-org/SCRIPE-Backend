using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Hrms.Application.Commands.EmployeeOperations;
using Hrms.Application.DTOs;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries.EmployeeOperations;

public sealed record GetEmployeeAdvancesQuery(
    string? StaffMemberId = null,
    EmployeeAdvanceStatus? Status = null
) : IQuery<Result<IReadOnlyList<EmployeeAdvanceDto>>>, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public sealed class GetEmployeeAdvancesQueryHandler(
    IEmployeeAdvanceRepository repo,
    IIdEncryptionService enc,
    ICurrentUser currentUser
) : IRequestHandler<GetEmployeeAdvancesQuery, Result<IReadOnlyList<EmployeeAdvanceDto>>>
{
    public async Task<Result<IReadOnlyList<EmployeeAdvanceDto>>> Handle(
        GetEmployeeAdvancesQuery query,
        CancellationToken ct
    )
    {
        var staffId = !string.IsNullOrWhiteSpace(query.StaffMemberId) ? enc.TryDecrypt(query.StaffMemberId) : null;
        var list = await repo.ListAsync(staffId, query.Status, ct);
        bool canView =
            currentUser.IsSuperAdmin
            || currentUser.HasPermission("payroll.view-sensitive")
            || currentUser.HasPermission("employee-advances.approve");
        return list.Select(a => EmployeeOperationsMapper.ToDto(a, enc, canView)).ToList();
    }
}

public sealed record GetEmployeePenaltiesQuery(
    string? StaffMemberId = null,
    EmployeePenaltyStatus? Status = null,
    int? ApplyYear = null,
    int? ApplyMonth = null
) : IQuery<Result<IReadOnlyList<EmployeePenaltyDto>>>, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public sealed class GetEmployeePenaltiesQueryHandler(
    IEmployeePenaltyRepository repo,
    IIdEncryptionService enc,
    ICurrentUser currentUser
) : IRequestHandler<GetEmployeePenaltiesQuery, Result<IReadOnlyList<EmployeePenaltyDto>>>
{
    public async Task<Result<IReadOnlyList<EmployeePenaltyDto>>> Handle(
        GetEmployeePenaltiesQuery query,
        CancellationToken ct
    )
    {
        var staffId = !string.IsNullOrWhiteSpace(query.StaffMemberId) ? enc.TryDecrypt(query.StaffMemberId) : null;
        var list = await repo.ListAsync(staffId, query.Status, query.ApplyYear, query.ApplyMonth, ct);
        bool canView =
            currentUser.IsSuperAdmin
            || currentUser.HasPermission("payroll.view-sensitive")
            || currentUser.HasPermission("employee-penalties.approve");
        return list.Select(p => EmployeeOperationsMapper.ToDto(p, enc, canView)).ToList();
    }
}

public sealed record GetEmployeeCustodyQuery(
    string? StaffMemberId = null,
    string? ProjectId = null,
    EmployeeCustodyStatus? Status = null,
    bool? OutstandingOnly = null
) : IQuery<Result<IReadOnlyList<EmployeeCustodyDto>>>, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public sealed class GetEmployeeCustodyQueryHandler(
    IEmployeeCustodyRepository repo,
    IIdEncryptionService enc
) : IRequestHandler<GetEmployeeCustodyQuery, Result<IReadOnlyList<EmployeeCustodyDto>>>
{
    public async Task<Result<IReadOnlyList<EmployeeCustodyDto>>> Handle(
        GetEmployeeCustodyQuery query,
        CancellationToken ct
    )
    {
        var staffId = !string.IsNullOrWhiteSpace(query.StaffMemberId) ? enc.TryDecrypt(query.StaffMemberId) : null;
        var projectId = !string.IsNullOrWhiteSpace(query.ProjectId) ? enc.TryDecrypt(query.ProjectId) : null;
        var list = await repo.ListAsync(staffId, projectId, query.Status, query.OutstandingOnly, ct);
        return list.Select(c => EmployeeOperationsMapper.ToDto(c, enc)).ToList();
    }
}
