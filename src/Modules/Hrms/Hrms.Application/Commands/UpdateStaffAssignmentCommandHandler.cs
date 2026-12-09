using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Hrms.Application.Abstractions;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands;

/// <summary>
/// Handler for UpdateStaffAssignmentCommand
/// </summary>
public sealed class UpdateStaffAssignmentCommandHandler
    : IRequestHandler<UpdateStaffAssignmentCommand, Result>
{
    private readonly IStaffAssignmentRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly IStaffReader _staffReader;
    private readonly IEntityTypeRegistry _entityTypes;
    private readonly IEntityExistenceRegistry _entityExistence;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly IStaffMemberRepository? _staffRepository;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;
    private readonly IOperationalScopeCacheStampService? _scopeCacheStamp;

    public UpdateStaffAssignmentCommandHandler(
        IStaffAssignmentRepository repository,
        IIdEncryptionService idEncryption,
        IHrmsUnitOfWork unitOfWork,
        IStaffReader staffReader,
        IEntityTypeRegistry entityTypes,
        IEntityExistenceRegistry entityExistence,
        ILocalizer localizer,
        ICurrentUser currentUser,
        IStaffMemberRepository? staffRepository = null,
        IOperationalScopeAccessResolver? scopeResolver = null,
        IOperationalScopeCacheStampService? scopeCacheStamp = null
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _staffReader = staffReader;
        _entityTypes = entityTypes;
        _entityExistence = entityExistence;
        _l = localizer;
        _currentUser = currentUser;
        _staffRepository = staffRepository;
        _scopeResolver = scopeResolver;
        _scopeCacheStamp = scopeCacheStamp;
    }

    public async Task<Result> Handle(UpdateStaffAssignmentCommand request, CancellationToken ct)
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

        var existingStaffResult = await HrmsBranchScopeHelper.EnsureCanAccessEncryptedStaffAsync(
            entity.StaffMemberId,
            _idEncryption,
            _staffRepository,
            _scopeResolver,
            _currentUser,
            _l,
            ct,
            "Operational branch scope denies modifying this staff assignment."
        );
        if (existingStaffResult.IsFailure)
        {
            return existingStaffResult.Error;
        }
        var existingStaff = existingStaffResult.Value;

        var targetStaffResult = await HrmsBranchScopeHelper.EnsureCanAccessEncryptedStaffAsync(
            request.StaffMemberId,
            _idEncryption,
            _staffRepository,
            _scopeResolver,
            _currentUser,
            _l,
            ct,
            "Operational branch scope denies reassigning to the target staff member."
        );
        if (targetStaffResult.IsFailure)
        {
            return targetStaffResult.Error;
        }
        var targetStaff = targetStaffResult.Value;

        var tenantId = entity.TenantId
            ?? HrmsBranchScopeHelper.ResolveEffectiveTenantId(_currentUser, null);
        if (tenantId.HasValue)
        {
            var readerCheck = await _staffReader.GetByIdAsync(tenantId.Value, targetStaff.Id, ct);
            if (readerCheck.IsFailure)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("staffMember"));
            }
        }

        var organizationUnitId = _idEncryption.TryDecrypt(request.OrganizationUnitId);
        if (organizationUnitId is null || organizationUnitId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("organizationUnit") }]
            );
        }

        if (tenantId.HasValue)
        {
            var exists = await OrganizationUnitValidator.ExistsAsync(
                organizationUnitId.Value,
                _entityTypes,
                _entityExistence,
                tenantId.Value,
                ct
            );
            if (!exists)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("organizationUnit"));
            }
        }

        entity.StaffMemberId = request.StaffMemberId;
        entity.OrganizationUnitId = request.OrganizationUnitId;
        entity.AssignmentType = request.AssignmentType;
        entity.ValidFrom = request.ValidFrom;
        entity.ValidTo = request.ValidTo;

        await _unitOfWork.SaveChangesAsync(ct);
        await HrmsBranchScopeHelper.BumpStaffScopeStampAsync(_scopeCacheStamp, targetStaff, ct);
        if (existingStaff.Id != targetStaff.Id)
        {
            await HrmsBranchScopeHelper.BumpStaffScopeStampAsync(
                _scopeCacheStamp,
                existingStaff,
                ct
            );
        }
        return Result.Success();
    }
}
