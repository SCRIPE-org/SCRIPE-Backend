using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Application.Abstractions;
using Hrms.Application.Common;
using Hrms.Application.DTOs;
using Hrms.Application.Mapping;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries;

public sealed record GetStaffPersonalRecordQuery(string StaffMemberId)
    : IQuery<Result<StaffPersonalRecordResponse?>>,
        IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public sealed class GetStaffPersonalRecordQueryHandler
    : IRequestHandler<GetStaffPersonalRecordQuery, Result<StaffPersonalRecordResponse?>>
{
    private readonly IStaffMemberRepository _staffRepository;
    private readonly IStaffPersonalRecordRepository _personalRecordRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly SecureIdMapper _ids;
    private readonly ICurrentUser _currentUser;

    public GetStaffPersonalRecordQueryHandler(
        IStaffMemberRepository staffRepository,
        IStaffPersonalRecordRepository personalRecordRepository,
        IIdEncryptionService idEncryption,
        SecureIdMapper ids,
        ICurrentUser currentUser
    )
    {
        _staffRepository = staffRepository;
        _personalRecordRepository = personalRecordRepository;
        _idEncryption = idEncryption;
        _ids = ids;
        _currentUser = currentUser;
    }

    public async Task<Result<StaffPersonalRecordResponse?>> Handle(
        GetStaffPersonalRecordQuery request,
        CancellationToken ct
    )
    {
        var staffId = _idEncryption.TryDecrypt(request.StaffMemberId);
        if (!staffId.HasValue || staffId == Guid.Empty)
        {
            return Error.Validation("InvalidId", "Invalid staff member ID.");
        }

        var staff = await _staffRepository.GetByIdAsync(staffId.Value, ct);
        if (staff is null)
        {
            return Error.NotFound("StaffNotFound", "Staff member not found.");
        }

        if (_currentUser.TenantId.HasValue)
        {
            if (staff.TenantId != _currentUser.TenantId)
                return Error.Forbidden(
                    ErrorCodes.TenantAccessDenied,
                    "Cross-tenant access forbidden."
                );
        }
        else if (!_currentUser.IsSuperAdmin)
        {
            return Error.Forbidden(ErrorCodes.TenantAccessDenied, "Cross-tenant access forbidden.");
        }

        var record = await _personalRecordRepository.GetByStaffMemberIdAsync(staff.Id, ct);
        if (record is null)
        {
            return Result.Success<StaffPersonalRecordResponse?>(null);
        }

        var dto = record.ToResponse(_ids);
        var canViewSensitive =
            _currentUser.IsSuperAdmin
            || _currentUser.HasPermission("personal-records.view-sensitive");
        return Result.Success<StaffPersonalRecordResponse?>(
            PersonalRecordMaskingHelper.ApplyMasking(dto, canViewSensitive)
        );
    }
}
