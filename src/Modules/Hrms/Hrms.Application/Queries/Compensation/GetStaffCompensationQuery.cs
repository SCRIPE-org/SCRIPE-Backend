using AstraFlow.Mediator;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Application.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries.Compensation;

public sealed record GetStaffCompensationQuery(
    string StaffMemberId,
    DateOnly? AsOfDate = null
) : IQuery<Result<StaffCompensationSummaryResponse>>;

public sealed class GetStaffCompensationQueryHandler : IRequestHandler<GetStaffCompensationQuery, Result<StaffCompensationSummaryResponse>>
{
    private readonly ICompensationRecordRepository _compensationRepository;
    private readonly IStaffMemberRepository _staffRepository;
    private readonly IEmploymentContractRepository _contractRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IMapper _mapper;
    private readonly ICurrentUser _currentUser;

    public GetStaffCompensationQueryHandler(
        ICompensationRecordRepository compensationRepository,
        IStaffMemberRepository staffRepository,
        IEmploymentContractRepository contractRepository,
        IIdEncryptionService idEncryption,
        IMapper mapper,
        ICurrentUser currentUser)
    {
        _compensationRepository = compensationRepository;
        _staffRepository = staffRepository;
        _contractRepository = contractRepository;
        _idEncryption = idEncryption;
        _mapper = mapper;
        _currentUser = currentUser;
    }

    public async Task<Result<StaffCompensationSummaryResponse>> Handle(GetStaffCompensationQuery query, CancellationToken ct)
    {
        var staffId = _idEncryption.TryDecrypt(query.StaffMemberId);
        if (!staffId.HasValue)
        {
            return Error.Validation("InvalidStaffId", "Invalid staff member ID.");
        }

        var staff = await _staffRepository.GetByIdAsync(staffId.Value, ct);
        if (staff is null)
        {
            return Error.NotFound("StaffNotFound", "Staff member not found.");
        }

        if (_currentUser.TenantId.HasValue)
        {
            if (staff.TenantId != _currentUser.TenantId)
                return Error.Forbidden(ErrorCodes.TenantAccessDenied, "Cross-tenant access forbidden.");
        }
        else if (!_currentUser.IsSuperAdmin)
        {
            return Error.Forbidden(ErrorCodes.TenantAccessDenied, "Cross-tenant access forbidden.");
        }

        var targetDate = query.AsOfDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var activeRecord = await _compensationRepository.GetActiveRateOnDateAsync(staff.Id, targetDate, ct);

        CompensationRecordResponse? activeRate = null;
        string source;

        if (activeRecord is not null)
        {
            activeRate = _mapper.Map<CompensationRecordResponse>(activeRecord);
            source = "CompensationRecord";
        }
        else
        {
            // Reconcile with signed contract baseline (P05 Invariant: no competing/parallel salaries)
            var activeContract = await _contractRepository.GetActiveContractByStaffMemberIdAsync(staff.Id, ct);
            if (activeContract is not null && activeContract.BaseSalary.HasValue)
            {
                activeRate = new CompensationRecordResponse(
                    Id: string.Empty,
                    StaffMemberId: _idEncryption.Encrypt(staff.Id),
                    WageBasis: WageBasis.Monthly,
                    BaseRate: activeContract.BaseSalary.Value,
                    Currency: string.IsNullOrWhiteSpace(activeContract.Currency) ? "EGP" : activeContract.Currency,
                    EffectiveFrom: DateOnly.FromDateTime(activeContract.StartDate),
                    EffectiveTo: activeContract.EndDate.HasValue ? DateOnly.FromDateTime(activeContract.EndDate.Value) : null,
                    SourceContractId: _idEncryption.Encrypt(activeContract.Id),
                    SourceContractNumber: activeContract.ContractNumber,
                    ChangeReason: $"Contractual Baseline ({activeContract.ContractNumber})",
                    Notes: "Remuneration baseline derived from active signed employment contract.",
                    IsActive: true,
                    CreatedAt: activeContract.CreatedAt
                );
                source = "EmploymentContractBaseline";
            }
            else
            {
                source = "None";
            }
        }

        // Fetch history records
        var historyEntities = await _compensationRepository.GetByStaffMemberIdAsync(staff.Id, ct);
        var history = historyEntities.Select(h => _mapper.Map<CompensationRecordResponse>(h)!).ToList();

        // Enforce strict confidentiality rules (strip rates server-side if caller lacks view rights)
        var canViewSalary = _currentUser.IsSuperAdmin ||
                            _currentUser.HasPermission("compensation.view") ||
                            _currentUser.HasPermission("employment-contracts.view-salary");

        if (!canViewSalary)
        {
            if (activeRate is not null)
            {
                activeRate = activeRate with { BaseRate = null };
            }

            history = history.Select(h => h with { BaseRate = null }).ToList();
        }

        var response = new StaffCompensationSummaryResponse(
            StaffMemberId: _idEncryption.Encrypt(staff.Id),
            StaffName: $"{staff.FirstName} {staff.LastName}".Trim(),
            ActiveRate: activeRate,
            Source: source,
            History: history
        );

        return Result.Success(response);
    }
}

