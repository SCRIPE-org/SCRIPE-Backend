using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Application.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries.Payroll;

public sealed record GetPayrollRunsQuery(
    string? PeriodId = null
) : IQuery<Result<IReadOnlyList<PayrollRunListResponse>>>, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public sealed class GetPayrollRunsQueryHandler : IRequestHandler<GetPayrollRunsQuery, Result<IReadOnlyList<PayrollRunListResponse>>>
{
    private readonly IPayrollRunRepository _runRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;

    public GetPayrollRunsQueryHandler(
        IPayrollRunRepository runRepository,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption)
    {
        _runRepository = runRepository;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
    }

    public async Task<Result<IReadOnlyList<PayrollRunListResponse>>> Handle(GetPayrollRunsQuery query, CancellationToken ct)
    {
        if (!_currentUser.TenantId.HasValue && !_currentUser.IsSuperAdmin)
        {
            return Error.Forbidden(ErrorCodes.TenantAccessDenied, "Tenant context is required.");
        }

        Guid? filterPeriodId = null;
        if (!string.IsNullOrWhiteSpace(query.PeriodId))
        {
            var decrypted = _idEncryption.TryDecrypt(query.PeriodId);
            if (!decrypted.HasValue || decrypted.Value == Guid.Empty)
            {
                return Error.Validation(ErrorCodes.InvalidFormat, "Invalid payroll period filter identifier.");
            }

            filterPeriodId = decrypted.Value;
        }

        var runs = await _runRepository.ListRunsAsync(filterPeriodId, ct);
        if (_currentUser.TenantId.HasValue)
        {
            runs = runs.Where(r => r.TenantId == _currentUser.TenantId.Value).ToList();
        }

        bool canViewSensitive = _currentUser.HasPermission("payroll.view-sensitive") ||
                                _currentUser.HasPermission("compensation.view");

        IReadOnlyList<PayrollRunListResponse> response = runs.Select(r => new PayrollRunListResponse(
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
        )).ToList();

        return Result.Success(response);
    }
}
