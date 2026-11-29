using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Hrms.Application.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries.Overview;

public sealed record GetWorkforceCensusReportQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? BranchId = null,
    string? DepartmentId = null,
    string? Status = null
) : IQuery<Result<PagedResult<WorkforceCensusReportItemDto>>>;

public sealed class GetWorkforceCensusReportQueryHandler
    : IRequestHandler<GetWorkforceCensusReportQuery, Result<PagedResult<WorkforceCensusReportItemDto>>>
{
    private readonly IHrmsOverviewRepository _overviewRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IBranchReader? _branchReader;
    private readonly IDepartmentReader? _departmentReader;
    private readonly ICurrentUser? _currentUser;

    public GetWorkforceCensusReportQueryHandler(
        IHrmsOverviewRepository overviewRepo,
        IIdEncryptionService idEncryption,
        IBranchReader? branchReader = null,
        IDepartmentReader? departmentReader = null,
        ICurrentUser? currentUser = null)
    {
        _overviewRepo = overviewRepo;
        _idEncryption = idEncryption;
        _branchReader = branchReader;
        _departmentReader = departmentReader;
        _currentUser = currentUser;
    }

    public async Task<Result<PagedResult<WorkforceCensusReportItemDto>>> Handle(
        GetWorkforceCensusReportQuery query,
        CancellationToken ct)
    {
        Guid? branchGuid = null;
        if (!string.IsNullOrEmpty(query.BranchId))
        {
            branchGuid = _idEncryption.TryDecrypt(query.BranchId);
        }

        Guid? deptGuid = null;
        if (!string.IsNullOrEmpty(query.DepartmentId))
        {
            deptGuid = _idEncryption.TryDecrypt(query.DepartmentId);
        }

        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        var page = Math.Max(query.Page, 1);

        var (items, totalCount) = await _overviewRepo.GetWorkforceCensusAsync(
            page,
            pageSize,
            query.Search,
            branchGuid,
            deptGuid,
            query.Status,
            ct);

        var tenantId = _currentUser?.TenantId;

        var branchNames = new Dictionary<Guid, string>();
        if (_branchReader != null && tenantId.HasValue && tenantId.Value != Guid.Empty)
        {
            foreach (var bId in items.Where(i => i.HomeBranchId.HasValue).Select(i => i.HomeBranchId!.Value).Distinct())
            {
                var branchRes = await _branchReader.GetByIdAsync(tenantId.Value, bId, ct);
                if (branchRes.IsSuccess && !string.IsNullOrWhiteSpace(branchRes.Value?.Name))
                {
                    branchNames[bId] = branchRes.Value.Name;
                }
            }
        }

        var deptNames = new Dictionary<Guid, string>();
        if (_departmentReader != null && tenantId.HasValue && tenantId.Value != Guid.Empty)
        {
            foreach (var dId in items.Where(i => i.PrimaryDepartmentId.HasValue).Select(i => i.PrimaryDepartmentId!.Value).Distinct())
            {
                var deptRes = await _departmentReader.GetByIdAsync(tenantId.Value, dId, ct);
                if (deptRes.IsSuccess && deptRes.Value != null)
                {
                    var resolved = !string.IsNullOrWhiteSpace(deptRes.Value.NameEn)
                        ? deptRes.Value.NameEn
                        : deptRes.Value.Name;
                    if (!string.IsNullOrWhiteSpace(resolved))
                    {
                        deptNames[dId] = resolved;
                    }
                }
            }
        }

        var dtos = items.Select(i => new WorkforceCensusReportItemDto(
            _idEncryption.Encrypt(i.StaffMemberId),
            i.EmployeeCode,
            !string.IsNullOrWhiteSpace(i.FullName) ? i.FullName : $"{i.FirstName} {i.LastName}".Trim(),
            i.JobTitle,
            i.JobGradeName,
            i.HomeBranchId.HasValue ? _idEncryption.Encrypt(i.HomeBranchId.Value) : null,
            i.PrimaryDepartmentId.HasValue ? _idEncryption.Encrypt(i.PrimaryDepartmentId.Value) : null,
            DateOnly.FromDateTime(i.HireDate),
            i.Status,
            i.HomeBranchId.HasValue && branchNames.TryGetValue(i.HomeBranchId.Value, out var bName) ? bName : null,
            i.PrimaryDepartmentId.HasValue && deptNames.TryGetValue(i.PrimaryDepartmentId.Value, out var dName) ? dName : null
        )).ToList();

        var paged = new PagedResult<WorkforceCensusReportItemDto>(
            dtos,
            totalCount,
            page,
            pageSize
        );

        return Result<PagedResult<WorkforceCensusReportItemDto>>.Success(paged);
    }
}

