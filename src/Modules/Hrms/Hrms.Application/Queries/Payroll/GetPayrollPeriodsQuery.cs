using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Application.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries.Payroll;

public sealed record GetPayrollPeriodsQuery(string? SortBy = null, string? SortDirection = null)
    : IQuery<Result<IReadOnlyList<PayrollPeriodResponse>>>,
        IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public sealed class GetPayrollPeriodsQueryHandler
    : IRequestHandler<GetPayrollPeriodsQuery, Result<IReadOnlyList<PayrollPeriodResponse>>>
{
    private readonly IPayrollPeriodRepository _periodRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;

    public GetPayrollPeriodsQueryHandler(
        IPayrollPeriodRepository periodRepository,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser
    )
    {
        _periodRepository = periodRepository;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
    }

    public async Task<Result<IReadOnlyList<PayrollPeriodResponse>>> Handle(
        GetPayrollPeriodsQuery query,
        CancellationToken ct
    )
    {
        if (!_currentUser.TenantId.HasValue && !_currentUser.IsSuperAdmin)
        {
            return Error.Forbidden(ErrorCodes.TenantAccessDenied, "Tenant context is required.");
        }

        var periods = await _periodRepository.ListAsync(ct);
        if (_currentUser.TenantId.HasValue)
        {
            periods = periods.Where(p => p.TenantId == _currentUser.TenantId.Value).ToList();
        }

        var descending = SortCriteriaHelper.IsDescending(query.SortDirection);
        IOrderedEnumerable<Domain.Entities.PayrollPeriod> orderedPeriods =
            SortCriteriaHelper.NormalizeKey(query.SortBy) switch
            {
                "year" => descending
                    ? periods.OrderByDescending(p => p.Year)
                    : periods.OrderBy(p => p.Year),
                "month" => descending
                    ? periods.OrderByDescending(p => p.Month)
                    : periods.OrderBy(p => p.Month),
                "name" => descending
                    ? periods.OrderByDescending(p => p.Name, StringComparer.OrdinalIgnoreCase)
                    : periods.OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase),
                "startdate" => descending
                    ? periods.OrderByDescending(p => p.StartDate)
                    : periods.OrderBy(p => p.StartDate),
                "enddate" => descending
                    ? periods.OrderByDescending(p => p.EndDate)
                    : periods.OrderBy(p => p.EndDate),
                "status" => descending
                    ? periods.OrderByDescending(p => p.Status)
                    : periods.OrderBy(p => p.Status),
                "createdat" => descending
                    ? periods.OrderByDescending(p => p.CreatedAt)
                    : periods.OrderBy(p => p.CreatedAt),
                _ => periods.OrderByDescending(p => p.Year).ThenByDescending(p => p.Month),
            };

        IReadOnlyList<PayrollPeriodResponse> response = orderedPeriods
            .ThenBy(p => p.Id)
            .Select(p =>
            {
                var latestRun = p.PayrollRuns.OrderByDescending(r => r.CreatedAt).FirstOrDefault();
                return new PayrollPeriodResponse(
                    _idEncryption.Encrypt(p.Id),
                    p.Year,
                    p.Month,
                    p.StartDate,
                    p.EndDate,
                    p.Name,
                    p.Status,
                    p.PayrollRuns.Count,
                    latestRun != null ? _idEncryption.Encrypt(latestRun.Id) : null,
                    latestRun?.Status
                );
            })
            .ToList();

        return Result.Success(response);
    }
}
