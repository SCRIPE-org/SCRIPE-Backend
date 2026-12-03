using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Hrms.Application.Abstractions;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands;

/// <summary>
/// Handler for UpdateStaffMemberCommand
/// </summary>
public sealed class UpdateStaffMemberCommandHandler
    : IRequestHandler<UpdateStaffMemberCommand, Result>
{
    private readonly IStaffMemberRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly IAdminReader _adminReader;
    private readonly IUserReader _userReader;
    private readonly IBranchReader _branchReader;
    private readonly IDepartmentReader _departmentReader;
    private readonly IJobDefinitionRepository _jobDefinitionRepository;
    private readonly IJobGradeRepository _jobGradeRepository;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly IEmploymentLifecycleChangeRepository? _lifecycleRepository;

    public UpdateStaffMemberCommandHandler(
        IStaffMemberRepository repository,
        IIdEncryptionService idEncryption,
        IHrmsUnitOfWork unitOfWork,
        IAdminReader adminReader,
        IUserReader userReader,
        IBranchReader branchReader,
        IDepartmentReader departmentReader,
        IJobDefinitionRepository jobDefinitionRepository,
        IJobGradeRepository jobGradeRepository,
        ILocalizer localizer,
        ICurrentUser currentUser,
        IEmploymentLifecycleChangeRepository? lifecycleRepository = null
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _adminReader = adminReader;
        _userReader = userReader;
        _branchReader = branchReader;
        _departmentReader = departmentReader;
        _jobDefinitionRepository = jobDefinitionRepository;
        _jobGradeRepository = jobGradeRepository;
        _l = localizer;
        _currentUser = currentUser;
        _lifecycleRepository = lifecycleRepository;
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
        var id = decrypted.Value;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("staffMember"));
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

        bool ShouldClear(string fieldName) =>
            request.ClearFields?.Contains(fieldName, StringComparer.OrdinalIgnoreCase) == true;

        bool IsExplicitNullClear(string fieldName) =>
            request.ProvidedFields is not null
                ? request.ProvidedFields.Contains(fieldName)
                : fieldName
                    is nameof(UpdateStaffMemberCommand.Email)
                        or nameof(UpdateStaffMemberCommand.HomeBranchId);

        var tenantId = entity.TenantId ?? _currentUser.TenantId;
        if (!tenantId.HasValue)
        {
            if (
                !string.IsNullOrWhiteSpace(request.HomeBranchId)
                || !string.IsNullOrWhiteSpace(request.PrimaryDepartmentId)
                || (
                    request.AdditionalDepartmentIds != null
                    && request.AdditionalDepartmentIds.Count > 0
                )
                || !string.IsNullOrWhiteSpace(request.JobDefinitionId)
                || !string.IsNullOrWhiteSpace(request.JobGradeId)
                || !string.IsNullOrWhiteSpace(request.DirectManagerId)
            )
            {
                return Error.Unauthorized(
                    ErrorCodes.NotAuthenticated,
                    "A tenant context is required."
                );
            }
        }

        // Cross-module reference: IdentityUserId validation
        Guid? identityUserId = entity.IdentityUserId;
        if (!string.IsNullOrEmpty(request.IdentityUserId))
        {
            var decryptedIdentityUserId = _idEncryption.TryDecrypt(request.IdentityUserId);
            if (decryptedIdentityUserId is null || decryptedIdentityUserId == Guid.Empty)
            {
                return Error.NotFound(
                    ErrorCodes.InvalidId,
                    _l["entity.invalidId", new { entity = _l.Entity("user") }]
                );
            }

            if (entity.TenantId.HasValue)
            {
                var adminResult = await _adminReader.GetByIdAsync(
                    entity.TenantId.Value,
                    decryptedIdentityUserId.Value,
                    ct
                );
                if (adminResult.IsFailure)
                {
                    var userResult = await _userReader.GetByIdAsync(
                        entity.TenantId.Value,
                        decryptedIdentityUserId.Value,
                        ct
                    );
                    if (userResult.IsFailure)
                    {
                        return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));
                    }
                }
            }

            identityUserId = decryptedIdentityUserId.Value;
        }
        else if (
            request.IdentityUserId == ""
            || (
                request.IdentityUserId is null
                && ShouldClear(nameof(UpdateStaffMemberCommand.IdentityUserId))
            )
            || (
                request.IdentityUserId is null
                && request.ProvidedFields is not null
                && IsExplicitNullClear(nameof(UpdateStaffMemberCommand.IdentityUserId))
            )
        )
        {
            identityUserId = null;
        }

        // Employee code modification check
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

        // Home Branch validation (null preserves existing; empty string or ClearFields clears)
        Guid? homeBranchGuid = entity.HomeBranchId;
        string? newBranchName = null;
        if (!string.IsNullOrWhiteSpace(request.HomeBranchId))
        {
            var decBranch = _idEncryption.TryDecrypt(request.HomeBranchId);
            if (decBranch is null || decBranch == Guid.Empty)
            {
                return Error.NotFound(
                    ErrorCodes.InvalidId,
                    _l["entity.invalidId", new { entity = "Branch" }]
                );
            }
            var branchResult = await _branchReader.GetByIdAsync(
                tenantId!.Value,
                decBranch.Value,
                ct
            );
            if (branchResult.IsFailure)
            {
                return Error.NotFound(ErrorCodes.NotFound, "Branch not found in tenant.");
            }
            if (decBranch.Value != entity.HomeBranchId && !branchResult.Value.IsActive)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Cannot assign employee to an inactive branch."
                );
            }
            homeBranchGuid = decBranch.Value;
            newBranchName = branchResult.Value.Name;
        }
        else if (
            request.HomeBranchId == ""
            || ShouldClear(nameof(UpdateStaffMemberCommand.HomeBranchId))
            || IsExplicitNullClear(nameof(UpdateStaffMemberCommand.HomeBranchId))
        )
        {
            homeBranchGuid = null;
        }

        // Primary Department validation (null preserves existing; empty string or ClearFields clears)
        Guid? primaryDeptGuid = entity.PrimaryDepartmentId;
        string? newPrimaryDeptName = null;
        if (!string.IsNullOrWhiteSpace(request.PrimaryDepartmentId))
        {
            if (!homeBranchGuid.HasValue)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Home branch is required when assigning a primary department."
                );
            }
            var decDept = _idEncryption.TryDecrypt(request.PrimaryDepartmentId);
            if (decDept is null || decDept == Guid.Empty)
            {
                return Error.NotFound(
                    ErrorCodes.InvalidId,
                    _l["entity.invalidId", new { entity = "Department" }]
                );
            }
            var deptResult = await _departmentReader.GetByIdAsync(
                tenantId!.Value,
                decDept.Value,
                ct
            );
            if (deptResult.IsFailure)
            {
                return Error.NotFound(ErrorCodes.NotFound, "Department not found in tenant.");
            }
            if (decDept.Value != entity.PrimaryDepartmentId && !deptResult.Value.IsActive)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Cannot assign employee to an inactive department."
                );
            }
            if (homeBranchGuid.HasValue && deptResult.Value.BranchId != homeBranchGuid.Value)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Primary department must belong to the selected home branch."
                );
            }
            primaryDeptGuid = decDept.Value;
            newPrimaryDeptName = !string.IsNullOrWhiteSpace(deptResult.Value.NameEn)
                ? deptResult.Value.NameEn
                : deptResult.Value.Name;
        }
        else if (
            request.PrimaryDepartmentId == ""
            || ShouldClear(nameof(UpdateStaffMemberCommand.PrimaryDepartmentId))
            || (
                request.PrimaryDepartmentId is null
                && request.ProvidedFields is not null
                && IsExplicitNullClear(nameof(UpdateStaffMemberCommand.PrimaryDepartmentId))
            )
        )
        {
            primaryDeptGuid = null;
        }
        else if (
            primaryDeptGuid.HasValue
            && homeBranchGuid != entity.HomeBranchId
            && tenantId.HasValue
        )
        {
            if (!homeBranchGuid.HasValue)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Home branch is required when assigning a primary department."
                );
            }
            var existingDeptResult = await _departmentReader.GetByIdAsync(
                tenantId.Value,
                primaryDeptGuid.Value,
                ct
            );
            if (
                existingDeptResult.IsSuccess
                && existingDeptResult.Value.BranchId != homeBranchGuid.Value
            )
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Primary department must belong to the selected home branch."
                );
            }
        }

        // Additional Departments validation (null preserves existing; empty list or ClearFields clears)
        var prevAdditionalDepts = entity.AdditionalDepartmentIds?.ToList() ?? [];
        var additionalDeptGuids =
            request.AdditionalDepartmentIds is null
            && !ShouldClear(nameof(UpdateStaffMemberCommand.AdditionalDepartmentIds))
                ? prevAdditionalDepts.ToList()
                : new List<Guid>();
        if (request.AdditionalDepartmentIds != null && request.AdditionalDepartmentIds.Count > 0)
        {
            foreach (var rawId in request.AdditionalDepartmentIds)
            {
                if (string.IsNullOrWhiteSpace(rawId))
                    continue;
                if (!homeBranchGuid.HasValue)
                {
                    return Error.Validation(
                        ErrorCodes.ValidationFailed,
                        "Home branch is required when assigning additional departments."
                    );
                }
                var decDept = _idEncryption.TryDecrypt(rawId);
                if (decDept is null || decDept == Guid.Empty)
                {
                    return Error.NotFound(
                        ErrorCodes.InvalidId,
                        _l["entity.invalidId", new { entity = "Department" }]
                    );
                }
                if (decDept.Value == primaryDeptGuid)
                    continue; // skip duplicating primary
                var deptResult = await _departmentReader.GetByIdAsync(
                    tenantId!.Value,
                    decDept.Value,
                    ct
                );
                if (deptResult.IsFailure)
                {
                    return Error.NotFound(ErrorCodes.NotFound, "Department not found in tenant.");
                }
                if (!prevAdditionalDepts.Contains(decDept.Value) && !deptResult.Value.IsActive)
                {
                    return Error.Validation(
                        ErrorCodes.ValidationFailed,
                        "Cannot assign employee to an inactive additional department."
                    );
                }
                if (homeBranchGuid.HasValue && deptResult.Value.BranchId != homeBranchGuid.Value)
                {
                    return Error.Validation(
                        ErrorCodes.ValidationFailed,
                        "Additional departments must belong to the selected home branch."
                    );
                }
                if (!additionalDeptGuids.Contains(decDept.Value))
                {
                    additionalDeptGuids.Add(decDept.Value);
                }
            }
        }

        // Job Definition validation (null preserves existing; empty string or ClearFields clears)
        Guid? jobDefGuid = entity.JobDefinitionId;
        if (!string.IsNullOrWhiteSpace(request.JobDefinitionId))
        {
            var decJob = _idEncryption.TryDecrypt(request.JobDefinitionId);
            if (decJob is null || decJob == Guid.Empty)
            {
                return Error.NotFound(
                    ErrorCodes.InvalidId,
                    _l["entity.invalidId", new { entity = "Job Position" }]
                );
            }
            var jobDef = await _jobDefinitionRepository.GetByIdAsync(decJob.Value, ct);
            if (
                jobDef == null
                || jobDef.IsDeleted
                || (tenantId.HasValue && jobDef.TenantId != tenantId.Value)
            )
            {
                return Error.NotFound(ErrorCodes.NotFound, "Job Position not found.");
            }
            jobDefGuid = decJob.Value;
        }
        else if (
            request.JobDefinitionId == ""
            || ShouldClear(nameof(UpdateStaffMemberCommand.JobDefinitionId))
            || (
                request.JobDefinitionId is null
                && IsExplicitNullClear(nameof(UpdateStaffMemberCommand.JobDefinitionId))
            )
        )
        {
            jobDefGuid = null;
        }

        // Job Grade validation (null preserves existing; empty string or ClearFields clears)
        Guid? jobGradeGuid = entity.JobGradeId;
        if (!string.IsNullOrWhiteSpace(request.JobGradeId))
        {
            var decGrade = _idEncryption.TryDecrypt(request.JobGradeId);
            if (decGrade is null || decGrade == Guid.Empty)
            {
                return Error.NotFound(
                    ErrorCodes.InvalidId,
                    _l["entity.invalidId", new { entity = "Job Grade" }]
                );
            }
            var jobGrade = await _jobGradeRepository.GetByIdAsync(decGrade.Value, ct);
            if (
                jobGrade == null
                || jobGrade.IsDeleted
                || (tenantId.HasValue && jobGrade.TenantId != tenantId.Value)
            )
            {
                return Error.NotFound(ErrorCodes.NotFound, "Job Grade not found.");
            }
            jobGradeGuid = decGrade.Value;
        }
        else if (
            request.JobGradeId == ""
            || ShouldClear(nameof(UpdateStaffMemberCommand.JobGradeId))
            || (
                request.JobGradeId is null
                && IsExplicitNullClear(nameof(UpdateStaffMemberCommand.JobGradeId))
            )
        )
        {
            jobGradeGuid = null;
        }

        // Direct Manager validation (null preserves existing; empty string or ClearFields clears)
        Guid? managerGuid = entity.DirectManagerId;
        if (!string.IsNullOrWhiteSpace(request.DirectManagerId))
        {
            var decMgr = _idEncryption.TryDecrypt(request.DirectManagerId);
            if (decMgr is null || decMgr == Guid.Empty)
            {
                return Error.NotFound(
                    ErrorCodes.InvalidId,
                    _l["entity.invalidId", new { entity = _l.Entity("staffMember") }]
                );
            }

            if (decMgr.Value == entity.Id)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "An employee cannot be their own manager."
                );
            }

            var createsCycle = await _repository.CheckManagerCycleAsync(
                entity.Id,
                decMgr.Value,
                ct
            );
            if (createsCycle)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Direct manager assignment creates a cyclic reporting relationship."
                );
            }

            var manager = await _repository.GetByIdAsync(decMgr.Value, ct);
            if (
                manager == null
                || manager.IsDeleted
                || (tenantId.HasValue && manager.TenantId != tenantId.Value)
            )
            {
                return Error.NotFound(ErrorCodes.NotFound, "Direct manager not found in tenant.");
            }

            managerGuid = decMgr.Value;
        }
        else if (
            request.DirectManagerId == ""
            || ShouldClear(nameof(UpdateStaffMemberCommand.DirectManagerId))
            || (
                request.DirectManagerId is null
                && IsExplicitNullClear(nameof(UpdateStaffMemberCommand.DirectManagerId))
            )
        )
        {
            managerGuid = null;
        }

        var fullName = string.IsNullOrWhiteSpace(request.FullName)
            ? (
                !string.IsNullOrWhiteSpace(request.FirstName)
                || !string.IsNullOrWhiteSpace(request.LastName)
                    ? $"{request.FirstName} {request.LastName}".Trim()
                    : entity.FullName
            )
            : request.FullName.Trim();

        var firstName = !string.IsNullOrWhiteSpace(request.FirstName)
            ? request.FirstName.Trim()
            : (fullName ?? entity.FirstName);
        if (firstName.Length > 200)
            firstName = firstName.Substring(0, 200);

        var lastName = !string.IsNullOrWhiteSpace(request.LastName)
            ? request.LastName.Trim()
            : (string.IsNullOrWhiteSpace(request.FullName) ? entity.LastName : string.Empty);
        if (lastName.Length > 200)
            lastName = lastName.Substring(0, 200);

        var jobTitle = request.JobTitle;
        if (
            string.IsNullOrWhiteSpace(jobTitle)
            && jobDefGuid.HasValue
            && jobDefGuid != entity.JobDefinitionId
        )
        {
            var jobDef = await _jobDefinitionRepository.GetByIdAsync(jobDefGuid.Value, ct);
            if (jobDef != null && !string.IsNullOrWhiteSpace(jobDef.Title))
            {
                jobTitle = jobDef.Title;
            }
        }

        var prevBranch = entity.HomeBranchId;
        var prevPrimaryDept = entity.PrimaryDepartmentId;

        entity.IdentityUserId = identityUserId;
        entity.FullName = fullName;
        entity.FirstName = firstName;
        entity.LastName = lastName;
        if (ShouldClear(nameof(UpdateStaffMemberCommand.Email)) || request.Email == "")
        {
            entity.Email = null;
        }
        else if (
            IsExplicitNullClear(nameof(UpdateStaffMemberCommand.Email)) || request.Email is not null
        )
        {
            entity.Email = request.Email?.Trim();
        }

        if (
            ShouldClear(nameof(UpdateStaffMemberCommand.Phone))
            || request.Phone == ""
            || (
                request.Phone is null
                && request.ProvidedFields is not null
                && IsExplicitNullClear(nameof(UpdateStaffMemberCommand.Phone))
            )
        )
        {
            entity.Phone = null;
        }
        else if (request.Phone is not null)
        {
            entity.Phone =
                Core.Domain.Utilities.EgyptPhoneAndNationalIdValidator.NormalizePhoneOrTrim(
                    request.Phone
                );
        }

        if (
            ShouldClear(nameof(UpdateStaffMemberCommand.JobTitle))
            || request.JobTitle == ""
            || (
                request.JobTitle is null
                && request.ProvidedFields is not null
                && IsExplicitNullClear(nameof(UpdateStaffMemberCommand.JobTitle))
            )
        )
        {
            entity.JobTitle = null;
        }
        else if (!string.IsNullOrWhiteSpace(jobTitle))
        {
            entity.JobTitle = jobTitle.Trim();
        }
        if (request.HireDate.HasValue)
        {
            entity.HireDate = request.HireDate.Value;
        }
        entity.HomeBranchId = homeBranchGuid;
        entity.PrimaryDepartmentId = primaryDeptGuid;
        entity.AdditionalDepartmentIds = additionalDeptGuids;
        entity.JobDefinitionId = jobDefGuid;
        entity.JobGradeId = jobGradeGuid;
        entity.DirectManagerId = managerGuid;
        if (request.IsActive.HasValue)
        {
            entity.IsActive = request.IsActive.Value;
        }
        else if (!string.IsNullOrWhiteSpace(request.Status))
        {
            if (string.Equals(request.Status, "Active", StringComparison.OrdinalIgnoreCase))
            {
                entity.IsActive = true;
            }
            else if (
                string.Equals(request.Status, "Inactive", StringComparison.OrdinalIgnoreCase)
                || string.Equals(request.Status, "Ended", StringComparison.OrdinalIgnoreCase)
                || string.Equals(request.Status, "Terminated", StringComparison.OrdinalIgnoreCase)
            )
            {
                entity.IsActive = false;
            }
        }

        var orgPlacementChanged =
            homeBranchGuid != prevBranch
            || primaryDeptGuid != prevPrimaryDept
            || !prevAdditionalDepts
                .OrderBy(x => x)
                .SequenceEqual(additionalDeptGuids.OrderBy(x => x));

        if (orgPlacementChanged && _lifecycleRepository != null)
        {
            var prevBranchName = "Unassigned";
            if (prevBranch.HasValue && tenantId.HasValue)
            {
                var prevBranchRes = await _branchReader.GetByIdAsync(
                    tenantId.Value,
                    prevBranch.Value,
                    ct
                );
                if (prevBranchRes.IsSuccess && !string.IsNullOrWhiteSpace(prevBranchRes.Value.Name))
                {
                    prevBranchName = prevBranchRes.Value.Name;
                }
            }

            var prevDeptName = "Unassigned";
            if (prevPrimaryDept.HasValue && tenantId.HasValue)
            {
                var prevDeptRes = await _departmentReader.GetByIdAsync(
                    tenantId.Value,
                    prevPrimaryDept.Value,
                    ct
                );
                if (prevDeptRes.IsSuccess)
                {
                    var resolved = !string.IsNullOrWhiteSpace(prevDeptRes.Value.NameEn)
                        ? prevDeptRes.Value.NameEn
                        : prevDeptRes.Value.Name;
                    if (!string.IsNullOrWhiteSpace(resolved))
                    {
                        prevDeptName = resolved;
                    }
                }
            }

            var change = new EmploymentLifecycleChange
            {
                TenantId = entity.TenantId,
                StaffMemberId = entity.Id,
                ChangeType = homeBranchGuid != prevBranch ? "Transfer" : "DepartmentChange",
                EffectiveDate = DateTime.UtcNow.Date,
                Reason =
                    homeBranchGuid != prevBranch
                        ? "Profile branch & department update"
                        : "Profile department assignment update",
                PreviousHomeBranchId = prevBranch,
                NewHomeBranchId = homeBranchGuid,
                PreviousPrimaryDepartmentId = prevPrimaryDept,
                NewPrimaryDepartmentId = primaryDeptGuid,
                PreviousSummary = $"Branch: {prevBranchName}, Dept: {prevDeptName}",
                NewSummary =
                    $"Branch: {newBranchName ?? "Unassigned"}, Dept: {newPrimaryDeptName ?? "Unassigned"}",
            };

            await _lifecycleRepository.AddAsync(change, ct);
        }

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
