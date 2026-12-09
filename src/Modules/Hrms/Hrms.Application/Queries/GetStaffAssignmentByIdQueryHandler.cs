using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Application.DTOs;
using Hrms.Application.Mapping;
using Hrms.Application.Services;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries;

/// <summary>
/// Handler for GetStaffAssignmentByIdQuery
/// </summary>
public sealed class GetStaffAssignmentByIdQueryHandler
    : IRequestHandler<GetStaffAssignmentByIdQuery, Result<StaffAssignmentResponse>>
{
    private readonly IStaffAssignmentRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly SecureIdMapper _ids;
    private readonly ILocalizer _l;
    private readonly IStaffMemberRepository? _staffRepository;
    private readonly ICurrentUser? _currentUser;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public GetStaffAssignmentByIdQueryHandler(
        IStaffAssignmentRepository repository,
        IIdEncryptionService idEncryption,
        SecureIdMapper ids,
        ILocalizer localizer,
        IStaffMemberRepository? staffRepository = null,
        ICurrentUser? currentUser = null,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _ids = ids;
        _l = localizer;
        _staffRepository = staffRepository;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<StaffAssignmentResponse>> Handle(
        GetStaffAssignmentByIdQuery request,
        CancellationToken ct
    )
    {
        var decrypted = _idEncryption.TryDecrypt(request.Id);
        if (decrypted is null || decrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("staffAssignment") }]
            );
        }
        var id = decrypted.Value;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("staffAssignment"));
        }

        if (_currentUser is null)
        {
            return Error.Forbidden(ErrorCodes.TenantAccessDenied, "Cross-tenant access forbidden.");
        }

        if (_currentUser.TenantId.HasValue)
        {
            if (entity.TenantId != _currentUser.TenantId)
            {
                return Error.Forbidden(
                    ErrorCodes.TenantAccessDenied,
                    "Cross-tenant access forbidden."
                );
            }
        }
        else if (!_currentUser.IsSuperAdmin)
        {
            return Error.Forbidden(ErrorCodes.TenantAccessDenied, "Cross-tenant access forbidden.");
        }

        if (
            !await HrmsBranchScopeHelper.HasTenantWideScopeAsync(
                _scopeResolver,
                _currentUser,
                ct,
                entity.TenantId
            )
        )
        {
            var staffId = TryResolveStaffGuid(entity.StaffMemberId);
            var staff =
                staffId.HasValue && _staffRepository is not null
                    ? await _staffRepository.GetByIdAsync(staffId.Value, ct)
                    : null;
            if (
                staff is null
                || staff.IsDeleted
                || (
                    entity.TenantId.HasValue
                    && staff.TenantId.HasValue
                    && staff.TenantId != entity.TenantId
                )
                || !await HrmsBranchScopeHelper.CanAccessStaffBranchAsync(
                    _scopeResolver,
                    _currentUser,
                    staff.HomeBranchId,
                    ct,
                    entity.TenantId ?? staff.TenantId
                )
            )
            {
                return Error.Forbidden(
                    ErrorCodes.Forbidden,
                    "Access to this staff assignment's branch is not authorized."
                );
            }
        }

        return entity.ToResponse(_ids);
    }

    private Guid? TryResolveStaffGuid(string? rawOrEncrypted)
    {
        if (string.IsNullOrWhiteSpace(rawOrEncrypted))
        {
            return null;
        }

        var decrypted = _idEncryption.TryDecrypt(rawOrEncrypted);
        if (decrypted.HasValue && decrypted.Value != Guid.Empty)
        {
            return decrypted.Value;
        }

        return Guid.TryParse(rawOrEncrypted.Trim(), out var parsed) && parsed != Guid.Empty
            ? parsed
            : null;
    }
}
