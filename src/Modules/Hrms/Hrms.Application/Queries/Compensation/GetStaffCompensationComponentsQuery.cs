using Hrms.Application.Mapping;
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

public sealed record GetStaffCompensationComponentsQuery(
    string StaffMemberId,
    CompensationComponentCategory? Category = null,
    bool ActiveOnly = false
) : IQuery<Result<IReadOnlyList<CompensationComponentResponse>>>, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public sealed class GetStaffCompensationComponentsQueryHandler : IRequestHandler<GetStaffCompensationComponentsQuery, Result<IReadOnlyList<CompensationComponentResponse>>>
{
    private readonly ICompensationComponentRepository _componentRepository;
    private readonly IStaffMemberRepository _staffRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly SecureIdMapper _ids;
    private readonly ICurrentUser _currentUser;

    public GetStaffCompensationComponentsQueryHandler(
        ICompensationComponentRepository componentRepository,
        IStaffMemberRepository staffRepository,
        IIdEncryptionService idEncryption,
        SecureIdMapper ids,
        ICurrentUser currentUser)
    {
        _componentRepository = componentRepository;
        _staffRepository = staffRepository;
        _idEncryption = idEncryption;
        _ids = ids;
        _currentUser = currentUser;
    }

    public async Task<Result<IReadOnlyList<CompensationComponentResponse>>> Handle(GetStaffCompensationComponentsQuery query, CancellationToken ct)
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

        var components = await _componentRepository.GetByStaffMemberIdAsync(
            staff.Id,
            query.Category,
            query.ActiveOnly,
            ct);

        var canViewAmount = _currentUser.IsSuperAdmin ||
                            _currentUser.HasPermission("compensation-components.view") ||
                            _currentUser.HasPermission("compensation.view");

        var dtos = components.Select(c =>
        {
            var res = c.ToResponse(_ids);
            return canViewAmount ? res : res with { Amount = null };
        }).ToList();

        IReadOnlyList<CompensationComponentResponse> result = dtos;
        return Result.Success(result);
    }
}

