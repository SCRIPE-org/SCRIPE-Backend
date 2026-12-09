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
/// Handler for DeleteStaffAssignmentCommand
/// </summary>
public sealed class DeleteStaffAssignmentCommandHandler
    : IRequestHandler<DeleteStaffAssignmentCommand, Result>
{
    private readonly IStaffAssignmentRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser? _currentUser;
    private readonly IStaffMemberRepository? _staffRepository;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;
    private readonly IOperationalScopeCacheStampService? _scopeCacheStamp;

    public DeleteStaffAssignmentCommandHandler(
        IStaffAssignmentRepository repository,
        IIdEncryptionService idEncryption,
        IHrmsUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser? currentUser = null,
        IStaffMemberRepository? staffRepository = null,
        IOperationalScopeAccessResolver? scopeResolver = null,
        IOperationalScopeCacheStampService? scopeCacheStamp = null
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
        _staffRepository = staffRepository;
        _scopeResolver = scopeResolver;
        _scopeCacheStamp = scopeCacheStamp;
    }

    public async Task<Result> Handle(DeleteStaffAssignmentCommand request, CancellationToken ct)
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

        var tenantError = HrmsBranchScopeHelper.VerifyTenantOwnership(
            _currentUser,
            entity.TenantId
        );
        if (tenantError is not null)
        {
            return tenantError;
        }

        var staffResult = await HrmsBranchScopeHelper.EnsureCanAccessEncryptedStaffAsync(
            entity.StaffMemberId,
            _idEncryption,
            _staffRepository,
            _scopeResolver,
            _currentUser,
            _l,
            ct,
            "Operational branch scope denies deleting this staff assignment."
        );
        if (staffResult.IsFailure)
        {
            return staffResult.Error;
        }

        _repository.Delete(entity);
        await _unitOfWork.SaveChangesAsync(ct);
        await HrmsBranchScopeHelper.BumpStaffScopeStampAsync(
            _scopeCacheStamp,
            staffResult.Value,
            ct
        );

        return Result.Success();
    }
}
