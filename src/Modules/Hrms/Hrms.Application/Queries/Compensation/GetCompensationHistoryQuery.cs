using Hrms.Application.Mapping;
using AstraFlow.Mediator;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Application.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries.Compensation;

public sealed record GetCompensationHistoryQuery(
    string StaffMemberId
) : IQuery<Result<IReadOnlyList<CompensationRecordResponse>>>, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public sealed class GetCompensationHistoryQueryHandler : IRequestHandler<GetCompensationHistoryQuery, Result<IReadOnlyList<CompensationRecordResponse>>>
{
    private readonly ICompensationRecordRepository _compensationRepository;
    private readonly IStaffMemberRepository _staffRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly SecureIdMapper _ids;
    private readonly ICurrentUser _currentUser;

    public GetCompensationHistoryQueryHandler(
        ICompensationRecordRepository compensationRepository,
        IStaffMemberRepository staffRepository,
        IIdEncryptionService idEncryption,
        SecureIdMapper ids,
        ICurrentUser currentUser)
    {
        _compensationRepository = compensationRepository;
        _staffRepository = staffRepository;
        _idEncryption = idEncryption;
        _ids = ids;
        _currentUser = currentUser;
    }

    public async Task<Result<IReadOnlyList<CompensationRecordResponse>>> Handle(GetCompensationHistoryQuery query, CancellationToken ct)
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

        var records = await _compensationRepository.GetByStaffMemberIdAsync(staff.Id, ct);
        var responses = records.Select(r => r.ToResponse(_ids)).ToList();

        var canViewSalary = _currentUser.IsSuperAdmin ||
                            _currentUser.HasPermission("compensation.view") ||
                            _currentUser.HasPermission("employment-contracts.view-salary");

        if (!canViewSalary)
        {
            responses = responses.Select(r => r with { BaseRate = null }).ToList();
        }

        IReadOnlyList<CompensationRecordResponse> result = responses;
        return Result.Success(result);
    }
}

