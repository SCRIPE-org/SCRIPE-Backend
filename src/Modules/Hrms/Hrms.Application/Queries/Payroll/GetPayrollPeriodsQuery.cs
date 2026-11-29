using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Hrms.Application.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries.Payroll;

public sealed record GetPayrollPeriodsQuery : IQuery<Result<IReadOnlyList<PayrollPeriodResponse>>>;

public sealed class GetPayrollPeriodsQueryHandler : IRequestHandler<GetPayrollPeriodsQuery, Result<IReadOnlyList<PayrollPeriodResponse>>>
{
    private readonly IPayrollPeriodRepository _periodRepository;
    private readonly IIdEncryptionService _idEncryption;

    public GetPayrollPeriodsQueryHandler(
        IPayrollPeriodRepository periodRepository,
        IIdEncryptionService idEncryption)
    {
        _periodRepository = periodRepository;
        _idEncryption = idEncryption;
    }

    public async Task<Result<IReadOnlyList<PayrollPeriodResponse>>> Handle(GetPayrollPeriodsQuery query, CancellationToken ct)
    {
        var periods = await _periodRepository.ListAsync(ct);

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
