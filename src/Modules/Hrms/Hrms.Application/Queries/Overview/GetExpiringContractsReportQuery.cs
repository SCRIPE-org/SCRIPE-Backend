using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Application.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries.Overview;

public sealed record GetExpiringContractsReportQuery(
    int Page = 1,
    int PageSize = 20,
    int DaysAhead = 60,
    string? BranchId = null
) : IQuery<Result<PagedResult<ExpiringContractReportItemDto>>>;

public sealed class GetExpiringContractsReportQueryHandler
    : IRequestHandler<GetExpiringContractsReportQuery, Result<PagedResult<ExpiringContractReportItemDto>>>
{
    private readonly IHrmsOverviewRepository _overviewRepo;
    private readonly IIdEncryptionService _idEncryption;

    public GetExpiringContractsReportQueryHandler(
        IHrmsOverviewRepository overviewRepo,
        IIdEncryptionService idEncryption)
    {
        _overviewRepo = overviewRepo;
        _idEncryption = idEncryption;
    }

    public async Task<Result<PagedResult<ExpiringContractReportItemDto>>> Handle(
        GetExpiringContractsReportQuery query,
        CancellationToken ct)
    {
        Guid? branchGuid = null;
        if (!string.IsNullOrEmpty(query.BranchId))
        {
            branchGuid = _idEncryption.TryDecrypt(query.BranchId);
            if (!branchGuid.HasValue || branchGuid.Value == Guid.Empty)
            {
                return Error.Validation(ErrorCodes.InvalidFormat, "Invalid branch filter identifier.");
            }
        }

        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        var page = Math.Max(query.Page, 1);
        var daysAhead = Math.Clamp(query.DaysAhead, 1, 365);

        var (items, totalCount) = await _overviewRepo.GetExpiringContractsAsync(
            page,
            pageSize,
            daysAhead,
            branchGuid,
            ct);

        var dtos = items.Select(i => new ExpiringContractReportItemDto(
            _idEncryption.Encrypt(i.ContractId),
            i.ContractNumber,
            _idEncryption.Encrypt(i.StaffMemberId),
            $"{i.StaffFirstName} {i.StaffLastName}".Trim(),
            i.HomeBranchId.HasValue ? _idEncryption.Encrypt(i.HomeBranchId.Value) : null,
            i.ContractType,
            DateOnly.FromDateTime(i.StartDate),
            i.EndDate.HasValue ? DateOnly.FromDateTime(i.EndDate.Value) : null,
            i.DaysRemaining,
            i.Status
        )).ToList();

        var paged = new PagedResult<ExpiringContractReportItemDto>(
            dtos,
            totalCount,
            page,
            pageSize
        );

        return Result<PagedResult<ExpiringContractReportItemDto>>.Success(paged);
    }
}

