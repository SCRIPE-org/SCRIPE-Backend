using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Application.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Application.Services;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries.Payroll;

public sealed record GetPayrollRunsQuery(
    string? PeriodId = null,
    string? SortBy = null,
    string? SortDirection = null
) : IQuery<Result<IReadOnlyList<PayrollRunListResponse>>>, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public sealed class GetPayrollRunsQueryHandler
    : IRequestHandler<GetPayrollRunsQuery, Result<IReadOnlyList<PayrollRunListResponse>>>
{
    private readonly IPayrollRunRepository _runRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public GetPayrollRunsQueryHandler(
        IPayrollRunRepository runRepository,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _runRepository = runRepository;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<IReadOnlyList<PayrollRunListResponse>>> Handle(
        GetPayrollRunsQuery query,
        CancellationToken ct
    )
    {
        if (!_currentUser.TenantId.HasValue && !_currentUser.IsSuperAdmin)
        {
            return Error.Forbidden(ErrorCodes.TenantAccessDenied, "Tenant context is required.");
        }

        if (!await HrmsBranchScopeHelper.HasTenantWideScopeAsync(_scopeResolver, _currentUser, ct))
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "Tenant-wide operational scope is required to list payroll runs."
            );
        }

        Guid? filterPeriodId = null;
        if (!string.IsNullOrWhiteSpace(query.PeriodId))
        {
            var decrypted = _idEncryption.TryDecrypt(query.PeriodId);
            if (!decrypted.HasValue || decrypted.Value == Guid.Empty)
            {
                return Error.Validation(
                    ErrorCodes.InvalidFormat,
                    "Invalid payroll period filter identifier."
                );
            }

            filterPeriodId = decrypted.Value;
        }

        var runs = await _runRepository.ListRunsAsync(filterPeriodId, ct);
        if (_currentUser.TenantId.HasValue)
        {
            runs = runs.Where(r => r.TenantId == _currentUser.TenantId.Value).ToList();
        }

        bool canViewSensitive =
            _currentUser.HasPermission("payroll.view-sensitive")
            || _currentUser.HasPermission("compensation.view");

        var effectiveSortBy = SortCriteriaHelper.SuppressRestrictedSortBy(
            query.SortBy,
            null,
            canViewSensitive
                ? Array.Empty<string>()
                : new[] { "totalgrossearnings", "totalnetpayable" }
        );
        var descending = SortCriteriaHelper.IsDescending(query.SortDirection);
        IOrderedEnumerable<Domain.Entities.PayrollRun> orderedRuns = effectiveSortBy switch
        {
            "runnumber" => descending
                ? runs.OrderByDescending(r => r.RunNumber)
                : runs.OrderBy(r => r.RunNumber),
            "rundate" => descending
                ? runs.OrderByDescending(r => r.RunDate)
                : runs.OrderBy(r => r.RunDate),
            "status" => descending
                ? runs.OrderByDescending(r => r.Status)
                : runs.OrderBy(r => r.Status),
            "totalemployeescount" => descending
                ? runs.OrderByDescending(r => r.TotalEmployeesCount)
                : runs.OrderBy(r => r.TotalEmployeesCount),
            "needsreviewcount" => descending
                ? runs.OrderByDescending(r => r.NeedsReviewCount)
                : runs.OrderBy(r => r.NeedsReviewCount),
            "totalgrossearnings" => descending
                ? runs.OrderByDescending(r => r.TotalGrossEarnings)
                : runs.OrderBy(r => r.TotalGrossEarnings),
            "totalnetpayable" => descending
                ? runs.OrderByDescending(r => r.TotalNetPayable)
                : runs.OrderBy(r => r.TotalNetPayable),
            "paymentstatus" => descending
                ? runs.OrderByDescending(r => r.PaymentStatus)
                : runs.OrderBy(r => r.PaymentStatus),
            "createdat" => descending
                ? runs.OrderByDescending(r => r.CreatedAt)
                : runs.OrderBy(r => r.CreatedAt),
            _ => runs.OrderByDescending(r => r.RunDate).ThenByDescending(r => r.CreatedAt),
        };

        IReadOnlyList<PayrollRunListResponse> response = orderedRuns
            .ThenBy(r => r.Id)
            .Select(r => new PayrollRunListResponse(
                _idEncryption.Encrypt(r.Id),
                _idEncryption.Encrypt(r.PayrollPeriodId),
                r.PayrollPeriod?.Name ?? string.Empty,
                r.PayrollPeriod?.Year ?? 0,
                r.PayrollPeriod?.Month ?? 0,
                r.RunNumber,
                r.RunDate,
                r.Status,
                canViewSensitive ? r.TotalGrossEarnings : null,
                canViewSensitive ? r.TotalNetPayable : null,
                r.TotalEmployeesCount,
                r.NeedsReviewCount,
                r.Notes,
                IsRedacted: !canViewSensitive
            ))
            .ToList();

        return Result.Success(response);
    }
}
