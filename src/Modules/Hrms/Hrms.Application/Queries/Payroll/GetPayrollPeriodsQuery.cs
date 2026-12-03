using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Application.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries.Payroll;

public sealed record GetPayrollPeriodsQuery : IQuery<Result<IReadOnlyList<PayrollPeriodResponse>>>, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public sealed class GetPayrollPeriodsQueryHandler : IRequestHandler<GetPayrollPeriodsQuery, Result<IReadOnlyList<PayrollPeriodResponse>>>
{
    private readonly IPayrollPeriodRepository _periodRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;

    public GetPayrollPeriodsQueryHandler(
        IPayrollPeriodRepository periodRepository,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser)
    {
        _periodRepository = periodRepository;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
    }

    public async Task<Result<IReadOnlyList<PayrollPeriodResponse>>> Handle(GetPayrollPeriodsQuery query, CancellationToken ct)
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

        IReadOnlyList<PayrollPeriodResponse> response = periods.Select(p =>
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
        }).ToList();

        return Result.Success(response);
    }
}
