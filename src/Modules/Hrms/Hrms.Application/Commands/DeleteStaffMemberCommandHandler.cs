using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Hrms.Application.Abstractions;
using Hrms.Application.Services;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands;

/// <summary>
/// Handler for DeleteStaffMemberCommand
/// </summary>
public sealed class DeleteStaffMemberCommandHandler
    : IRequestHandler<DeleteStaffMemberCommand, Result>
{
    private readonly IStaffMemberRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser? _currentUser;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;
    private readonly IOperationalScopeCacheStampService? _scopeCacheStamp;

    public DeleteStaffMemberCommandHandler(
        IStaffMemberRepository repository,
        IIdEncryptionService idEncryption,
        IHrmsUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser? currentUser = null,
        IOperationalScopeAccessResolver? scopeResolver = null,
        IOperationalScopeCacheStampService? scopeCacheStamp = null
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
        _scopeCacheStamp = scopeCacheStamp;
    }

    public async Task<Result> Handle(DeleteStaffMemberCommand request, CancellationToken ct)
    {
        var decrypted = _idEncryption.TryDecrypt(request.Id);
        if (decrypted is null || decrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("staffMember") }]
            );
        }
        var id = decrypted.Value;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("staffMember"));
        }

        if (_currentUser?.TenantId.HasValue == true)
        {
            var tenantError = HrmsBranchScopeHelper.VerifyTenantOwnership(
                _currentUser,
                entity.TenantId
            );
            if (tenantError is not null)
            {
                return Error.Forbidden(tenantError.Code, tenantError.Message);
            }
        }
        else if (
            _currentUser is null
            || !_currentUser.IsSuperAdmin
            || _currentUser.IsPersonalAccessToken
        )
        {
            return Error.Forbidden(ErrorCodes.TenantAccessDenied, "Cross-tenant access forbidden.");
        }

        if (
            !await HrmsBranchScopeHelper.CanAccessStaffBranchAsync(
                _scopeResolver,
                _currentUser,
                entity.HomeBranchId,
                ct,
                entity.TenantId
            )
        )
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "Operational branch scope denies deleting this staff member."
            );
        }

        var blockerReason = await _repository.FindDeletionBlockerReasonAsync(id, request.Id, ct);
        if (!string.IsNullOrWhiteSpace(blockerReason))
        {
            return Error.Conflict("EmployeeHasOperationalHistory", blockerReason);
        }

        // Raised BEFORE Delete and inside the same unit of work, so the
        // "hrms.staff-member deleted" record reaches the outbox in the same transaction as the delete
        // -- see StaffMember.RaiseDeletedEvent. This type is a primary EntityReference target, so
        // this line is what keeps a custom field on another record from pointing at a staff member who
        // no longer exists.
        entity.RaiseDeletedEvent();

        _repository.Delete(entity);
        await _unitOfWork.SaveChangesAsync(ct);
        await HrmsBranchScopeHelper.BumpStaffScopeStampAsync(_scopeCacheStamp, entity, ct);

        return Result.Success();
    }
}
