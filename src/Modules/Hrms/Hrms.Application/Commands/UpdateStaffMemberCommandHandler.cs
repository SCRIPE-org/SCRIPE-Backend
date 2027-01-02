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
/// Handler for <see cref="UpdateStaffMemberCommand"/> enforcing fail-closed source and target
/// operational branch scope alongside <see cref="IOperationalScopeCacheStampService"/> invalidation.
/// </summary>
public sealed partial class UpdateStaffMemberCommandHandler
    : IRequestHandler<UpdateStaffMemberCommand, Result>
{
    private readonly IStaffMemberRepository _repository;
    private readonly IDistributedLock? _linkLocks;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly IUserReader _userReader;
    private readonly ICustomerAccountReader _customerAccountReader;
    private readonly IBranchReader _branchReader;
    private readonly IDepartmentReader _departmentReader;
    private readonly IJobDefinitionRepository _jobDefinitionRepository;
    private readonly IJobGradeRepository _jobGradeRepository;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly IEmploymentLifecycleChangeRepository? _lifecycleRepository;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;
    private readonly IOperationalScopeCacheStampService? _scopeCacheStamp;

    public UpdateStaffMemberCommandHandler(
        IStaffMemberRepository repository,
        IIdEncryptionService idEncryption,
        IHrmsUnitOfWork unitOfWork,
        IUserReader userReader,
        ICustomerAccountReader customerAccountReader,
        IBranchReader branchReader,
        IDepartmentReader departmentReader,
        IJobDefinitionRepository jobDefinitionRepository,
        IJobGradeRepository jobGradeRepository,
        ILocalizer localizer,
        ICurrentUser currentUser,
        IEmploymentLifecycleChangeRepository? lifecycleRepository = null,
        IOperationalScopeAccessResolver? scopeResolver = null,
        IOperationalScopeCacheStampService? scopeCacheStamp = null,
        IDistributedLock? linkLocks = null
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _linkLocks = linkLocks;
        _userReader = userReader;
        _customerAccountReader = customerAccountReader;
        _branchReader = branchReader;
        _departmentReader = departmentReader;
        _jobDefinitionRepository = jobDefinitionRepository;
        _jobGradeRepository = jobGradeRepository;
        _l = localizer;
        _currentUser = currentUser;
        _lifecycleRepository = lifecycleRepository;
        _scopeResolver = scopeResolver;
        _scopeCacheStamp = scopeCacheStamp;
    }

    public async Task<Result> Handle(UpdateStaffMemberCommand request, CancellationToken ct)
    {
        var decrypted = _idEncryption.TryDecrypt(request.Id);
        if (decrypted is null || decrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("staffMember") }]
            );
        }

        var entity = await _repository.GetByIdAsync(decrypted.Value, ct);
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
            || !_currentUser.IsSuperUser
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
                "Operational branch scope denies modifying this staff member."
            );
        }

        if (request.RowVersion is not null)
        {
            var currentRowVersion = BitConverter.GetBytes(
                (entity.ModifiedAt ?? entity.CreatedAt).ToUniversalTime().Ticks
            );
            if (!currentRowVersion.AsSpan().SequenceEqual(request.RowVersion))
            {
                return Error.Conflict(
                    ErrorCodes.ConcurrencyConflict,
                    "The employee record was modified by another user. Reload and retry."
                );
            }
        }

        var tenantId =
            entity.TenantId ?? HrmsBranchScopeHelper.ResolveEffectiveTenantId(_currentUser, null);
        if (!tenantId.HasValue && HasCrossEntityReferences(request))
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        var identityResult = await ResolveIdentityUserAsync(request, entity, ct);
        if (identityResult.IsFailure)
        {
            return identityResult.Error;
        }

        await using var lease = new StaffIdentityLinkLease(_linkLocks, _unitOfWork);
        var requestedLink = identityResult.Value;
        if (
            entity.TenantId is Guid linkTenant
            && (
                requestedLink != entity.IdentityUserId
                || !string.IsNullOrEmpty(request.IdentityUserId)
            )
        )
        {
            if (!await lease.TryAcquireAsync(linkTenant, entity.IdentityUserId, requestedLink, ct))
                return Error.Conflict(
                    ErrorCodes.ConcurrencyConflict,
                    "The staff account link is being updated. Retry the request."
                );
            if (
                requestedLink is Guid userId
                && await _repository.ExistsByIdentityUserIdAsync(linkTenant, userId, entity.Id, ct)
            )
                return Error.Conflict(ErrorCodes.AlreadyExists, _l.AlreadyExists("staffMember"));
        }

        if (
            !string.IsNullOrWhiteSpace(request.EmployeeCode)
            && !string.Equals(
                request.EmployeeCode.Trim(),
                entity.EmployeeCode,
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            var trimmedCode = request.EmployeeCode.Trim();
            var existingByCode = await _repository.GetByCodeAsync(trimmedCode, tenantId, ct);
            if (existingByCode != null && existingByCode.Id != entity.Id)
            {
                return Error.Validation(ErrorCodes.AlreadyExists, "Employee code already exists.");
            }
            entity.EmployeeCode = trimmedCode;
        }

        var placementResult = await ResolveOrgPlacementAsync(request, entity, tenantId, ct);
        if (placementResult.IsFailure)
        {
            return placementResult.Error;
        }
        var placement = placementResult.Value;

        var prevEmail = entity.Email;
        var prevPhone = entity.Phone;
        var prevBranch = entity.HomeBranchId;
        var prevPrimaryDept = entity.PrimaryDepartmentId;
        var prevAdditionalDepts = entity.AdditionalDepartmentIds?.ToList() ?? [];
        var prevIdentityUserId = entity.IdentityUserId;
        var prevIsActive = entity.IsActive;

        await ApplyProfileFieldsAsync(
            request,
            entity,
            identityResult.Value,
            placement.JobDefGuid,
            ct
        );

        if (tenantId.HasValue)
        {
            if (
                !string.IsNullOrWhiteSpace(entity.Email)
                && !string.Equals(entity.Email, prevEmail, StringComparison.OrdinalIgnoreCase)
                && await _repository.ExistsByEmailAsync(tenantId.Value, entity.Email, entity.Id, ct)
            )
            {
                return Error.Conflict(
                    ErrorCodes.AlreadyExists,
                    "An employee with this email address already exists."
                );
            }

            if (
                !string.IsNullOrWhiteSpace(entity.Phone)
                && !string.Equals(entity.Phone, prevPhone, StringComparison.Ordinal)
                && await _repository.ExistsByPhoneAsync(tenantId.Value, entity.Phone, entity.Id, ct)
            )
            {
                return Error.Conflict(
                    ErrorCodes.AlreadyExists,
                    "An employee with this phone number already exists."
                );
            }
        }
        entity.HomeBranchId = placement.HomeBranchGuid;
        entity.PrimaryDepartmentId = placement.PrimaryDeptGuid;
        entity.AdditionalDepartmentIds = placement.AdditionalDeptGuids;
        entity.JobDefinitionId = placement.JobDefGuid;
        entity.JobGradeId = placement.JobGradeGuid;
        entity.DirectManagerId = placement.ManagerGuid;
        ApplyActiveStatus(request, entity);

        var orgPlacementChanged =
            placement.HomeBranchGuid != prevBranch
            || placement.PrimaryDeptGuid != prevPrimaryDept
            || !prevAdditionalDepts
                .OrderBy(x => x)
                .SequenceEqual(placement.AdditionalDeptGuids.OrderBy(x => x));

        if (orgPlacementChanged && _lifecycleRepository != null)
        {
            await RecordLifecycleChangeAsync(
                entity,
                tenantId,
                prevBranch,
                placement.HomeBranchGuid,
                prevPrimaryDept,
                placement.PrimaryDeptGuid,
                placement.NewBranchName,
                placement.NewPrimaryDeptName,
                ct
            );
        }

        await _unitOfWork.SaveChangesAsync(ct);

        if (
            orgPlacementChanged
            || entity.IdentityUserId != prevIdentityUserId
            || entity.IsActive != prevIsActive
        )
        {
            await HrmsBranchScopeHelper.BumpStaffScopeStampAsync(_scopeCacheStamp, entity, ct);
            if (prevIdentityUserId.HasValue && prevIdentityUserId != entity.IdentityUserId)
            {
                await HrmsBranchScopeHelper.BumpUserScopeStampAsync(
                    _scopeCacheStamp,
                    prevIdentityUserId,
                    entity.TenantId,
                    ct
                );
            }
        }

        return Result.Success();
    }

    private static bool ShouldClear(UpdateStaffMemberCommand request, string fieldName) =>
        request.ClearFields?.Contains(fieldName, StringComparer.OrdinalIgnoreCase) == true;

    private static bool IsExplicitNullClear(UpdateStaffMemberCommand request, string fieldName) =>
        request.ProvidedFields is not null
            ? request.ProvidedFields.Contains(fieldName)
            : fieldName
                is nameof(UpdateStaffMemberCommand.Email)
                    or nameof(UpdateStaffMemberCommand.HomeBranchId);

    private static bool HasCrossEntityReferences(UpdateStaffMemberCommand request) =>
        !string.IsNullOrWhiteSpace(request.HomeBranchId)
        || !string.IsNullOrWhiteSpace(request.PrimaryDepartmentId)
        || (request.AdditionalDepartmentIds != null && request.AdditionalDepartmentIds.Count > 0)
        || !string.IsNullOrWhiteSpace(request.JobDefinitionId)
        || !string.IsNullOrWhiteSpace(request.JobGradeId)
        || !string.IsNullOrWhiteSpace(request.DirectManagerId);
}
