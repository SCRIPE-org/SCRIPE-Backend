using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Enums;
using Core.Domain.Utilities;
using Hrms.Application.Common;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Services;

/// <summary>
/// Shared staff member creation orchestrator reused by direct employee creation and candidate conversion.
/// </summary>
public sealed class StaffMemberCreationService : IStaffMemberCreationService
{
    private const string EmployeeSequenceKey = "hrms-employee";
    private const string EmployeeSequencePattern = "EMP-{000000}";

    private readonly IStaffMemberRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IUserReader _userReader;
    private readonly ICustomerAccountReader _customerAccountReader;
    private readonly IBranchReader _branchReader;
    private readonly IDepartmentReader _departmentReader;
    private readonly IJobDefinitionRepository _jobDefinitionRepository;
    private readonly IJobGradeRepository _jobGradeRepository;
    private readonly ILocalizer _l;
    private readonly IFeatureChecker _featureChecker;
    private readonly IEmploymentLifecycleChangeRepository? _lifecycleRepository;
    private readonly ISequenceGenerator? _sequenceGenerator;

    public StaffMemberCreationService(
        IStaffMemberRepository repository,
        IIdEncryptionService idEncryption,
        IUserReader userReader,
        ICustomerAccountReader customerAccountReader,
        IBranchReader branchReader,
        IDepartmentReader departmentReader,
        IJobDefinitionRepository jobDefinitionRepository,
        IJobGradeRepository jobGradeRepository,
        ILocalizer localizer,
        IFeatureChecker featureChecker,
        IEmploymentLifecycleChangeRepository? lifecycleRepository = null,
        ISequenceGenerator? sequenceGenerator = null
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _userReader = userReader;
        _customerAccountReader = customerAccountReader;
        _branchReader = branchReader;
        _departmentReader = departmentReader;
        _jobDefinitionRepository = jobDefinitionRepository;
        _jobGradeRepository = jobGradeRepository;
        _l = localizer;
        _featureChecker = featureChecker;
        _lifecycleRepository = lifecycleRepository;
        _sequenceGenerator = sequenceGenerator;
    }

    public async Task<Result<StaffMemberCreationResult>> CreateAsync(
        StaffMemberCreationInput input,
        CancellationToken ct = default
    )
    {
        var tenantId = input.TenantId;
        if (tenantId == Guid.Empty)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        var maxStaff = await _featureChecker.GetLimitAsync(tenantId, "Hrms.Staff.MaxPerTenant", ct);
        if (maxStaff >= 0)
        {
            var currentCount = await _repository.CountAsync(
                x => x.TenantId == tenantId && !x.IsDeleted,
                ct
            );
            if (currentCount >= maxStaff)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    $"Maximum staff profiles limit reached ({maxStaff})."
                );
            }
        }

        // Cross-module reference: IdentityUserId validation
        Guid? identityUserId = null;
        if (!string.IsNullOrEmpty(input.IdentityUserId))
        {
            var decryptedIdentityUserId = _idEncryption.TryDecrypt(input.IdentityUserId);
            if (decryptedIdentityUserId is null || decryptedIdentityUserId == Guid.Empty)
            {
                return Error.NotFound(
                    ErrorCodes.InvalidId,
                    _l["entity.invalidId", new { entity = _l.Entity("user") }]
                );
            }

            if (
                !await IdentityUserReferenceValidator.ExistsInExactlyOneFamilyAsync(
                    _userReader,
                    _customerAccountReader,
                    tenantId,
                    decryptedIdentityUserId.Value,
                    ct
                )
            )
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));
            }

            if (
                await _repository.ExistsByIdentityUserIdAsync(
                    tenantId,
                    decryptedIdentityUserId.Value,
                    null,
                    ct
                )
            )
            {
                return Error.Conflict(ErrorCodes.AlreadyExists, _l.AlreadyExists("staffMember"));
            }

            identityUserId = decryptedIdentityUserId.Value;
        }

        // Employee Code auto-generation or uniqueness validation
        string employeeCode;
        if (string.IsNullOrWhiteSpace(input.EmployeeCode))
        {
            if (_sequenceGenerator is not null)
            {
                employeeCode = await _sequenceGenerator.NextAsync(
                    tenantId,
                    EmployeeSequenceKey,
                    EmployeeSequencePattern,
                    SequenceResetPeriod.None,
                    ct
                );

                // Ensure durability if existing tenant records predated SequenceGenerator seeding
                if (await _repository.GetByCodeAsync(employeeCode, tenantId, ct) is not null)
                {
                    var fallbackCode = await _repository.GetNextEmployeeCodeAsync(tenantId, ct);
                    if (
                        fallbackCode.StartsWith("EMP-", StringComparison.OrdinalIgnoreCase)
                        && long.TryParse(fallbackCode.AsSpan(4), out var nextNumeric)
                        && nextNumeric > 1
                    )
                    {
                        await _sequenceGenerator.EnsureFloorAsync(
                            tenantId,
                            EmployeeSequenceKey,
                            nextNumeric - 1,
                            SequenceResetPeriod.None,
                            ct
                        );
                        employeeCode = await _sequenceGenerator.NextAsync(
                            tenantId,
                            EmployeeSequenceKey,
                            EmployeeSequencePattern,
                            SequenceResetPeriod.None,
                            ct
                        );
                    }
                    else
                    {
                        employeeCode = fallbackCode;
                    }
                }
            }
            else
            {
                employeeCode = await _repository.GetNextEmployeeCodeAsync(tenantId, ct);
            }
        }
        else
        {
            var trimmedCode = input.EmployeeCode.Trim();
            var existingByCode = await _repository.GetByCodeAsync(trimmedCode, tenantId, ct);
            if (existingByCode != null)
            {
                return Error.Validation(ErrorCodes.AlreadyExists, "Employee code already exists.");
            }
            employeeCode = trimmedCode;
        }

        // Home Branch validation
        Guid? homeBranchGuid = null;
        string? homeBranchName = null;
        if (!string.IsNullOrWhiteSpace(input.HomeBranchId))
        {
            var decrypted = _idEncryption.TryDecrypt(input.HomeBranchId);
            if (decrypted is null || decrypted == Guid.Empty)
            {
                return Error.NotFound(
                    ErrorCodes.InvalidId,
                    _l["entity.invalidId", new { entity = "Branch" }]
                );
            }
            homeBranchGuid = decrypted.Value;
        }
        else if (input.HomeBranchGuid.HasValue && input.HomeBranchGuid.Value != Guid.Empty)
        {
            homeBranchGuid = input.HomeBranchGuid.Value;
        }

        if (homeBranchGuid.HasValue)
        {
            var branchResult = await _branchReader.GetByIdAsync(tenantId, homeBranchGuid.Value, ct);
            if (branchResult.IsFailure)
            {
                return Error.NotFound(ErrorCodes.NotFound, "Branch not found in tenant.");
            }
            if (!branchResult.Value.IsActive)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Cannot assign employee to an inactive branch."
                );
            }
            homeBranchName = branchResult.Value.Name;
        }

        // Primary Department validation
        Guid? primaryDeptGuid = null;
        string? primaryDeptName = null;
        if (!string.IsNullOrWhiteSpace(input.PrimaryDepartmentId))
        {
            var decrypted = _idEncryption.TryDecrypt(input.PrimaryDepartmentId);
            if (decrypted is null || decrypted == Guid.Empty)
            {
                return Error.NotFound(
                    ErrorCodes.InvalidId,
                    _l["entity.invalidId", new { entity = "Department" }]
                );
            }
            primaryDeptGuid = decrypted.Value;
        }
        else if (
            input.PrimaryDepartmentGuid.HasValue
            && input.PrimaryDepartmentGuid.Value != Guid.Empty
        )
        {
            primaryDeptGuid = input.PrimaryDepartmentGuid.Value;
        }

        if (primaryDeptGuid.HasValue)
        {
            if (!homeBranchGuid.HasValue)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Home branch is required when assigning a primary department."
                );
            }
            var deptResult = await _departmentReader.GetByIdAsync(
                tenantId,
                primaryDeptGuid.Value,
                ct
            );
            if (deptResult.IsFailure)
            {
                return Error.NotFound(ErrorCodes.NotFound, "Department not found in tenant.");
            }
            if (!deptResult.Value.IsActive)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Cannot assign employee to an inactive department."
                );
            }
            if (deptResult.Value.BranchId != homeBranchGuid.Value)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Primary department must belong to the selected home branch."
                );
            }
            primaryDeptName = !string.IsNullOrWhiteSpace(deptResult.Value.NameEn)
                ? deptResult.Value.NameEn
                : deptResult.Value.Name;
        }

        // Additional Departments validation
        var additionalDeptGuids = new List<Guid>();
        if (input.AdditionalDepartmentIds != null && input.AdditionalDepartmentIds.Count > 0)
        {
            foreach (var rawId in input.AdditionalDepartmentIds)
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
                var decrypted = _idEncryption.TryDecrypt(rawId);
                if (decrypted is null || decrypted == Guid.Empty)
                {
                    return Error.NotFound(
                        ErrorCodes.InvalidId,
                        _l["entity.invalidId", new { entity = "Department" }]
                    );
                }
                if (decrypted.Value == primaryDeptGuid)
                    continue;
                var deptResult = await _departmentReader.GetByIdAsync(
                    tenantId,
                    decrypted.Value,
                    ct
                );
                if (deptResult.IsFailure)
                {
                    return Error.NotFound(ErrorCodes.NotFound, "Department not found in tenant.");
                }
                if (!deptResult.Value.IsActive)
                {
                    return Error.Validation(
                        ErrorCodes.ValidationFailed,
                        "Cannot assign employee to an inactive additional department."
                    );
                }
                if (deptResult.Value.BranchId != homeBranchGuid.Value)
                {
                    return Error.Validation(
                        ErrorCodes.ValidationFailed,
                        "Additional departments must belong to the selected home branch."
                    );
                }
                if (!additionalDeptGuids.Contains(decrypted.Value))
                {
                    additionalDeptGuids.Add(decrypted.Value);
                }
            }
        }

        // Job Definition validation
        Guid? jobDefGuid = null;
        JobDefinition? resolvedJobDef = null;
        if (!string.IsNullOrWhiteSpace(input.JobDefinitionId))
        {
            var decrypted = _idEncryption.TryDecrypt(input.JobDefinitionId);
            if (decrypted is null || decrypted == Guid.Empty)
            {
                return Error.NotFound(
                    ErrorCodes.InvalidId,
                    _l["entity.invalidId", new { entity = "Job Position" }]
                );
            }
            jobDefGuid = decrypted.Value;
        }
        else if (input.JobDefinitionGuid.HasValue && input.JobDefinitionGuid.Value != Guid.Empty)
        {
            jobDefGuid = input.JobDefinitionGuid.Value;
        }

        if (jobDefGuid.HasValue)
        {
            var jobDef = await _jobDefinitionRepository.GetByIdAsync(jobDefGuid.Value, ct);
            if (jobDef == null || jobDef.IsDeleted || jobDef.TenantId != tenantId)
            {
                return Error.NotFound(ErrorCodes.NotFound, "Job Position not found.");
            }
            resolvedJobDef = jobDef;
        }

        // Job Grade validation
        Guid? jobGradeGuid = null;
        if (!string.IsNullOrWhiteSpace(input.JobGradeId))
        {
            var decrypted = _idEncryption.TryDecrypt(input.JobGradeId);
            if (decrypted is null || decrypted == Guid.Empty)
            {
                return Error.NotFound(
                    ErrorCodes.InvalidId,
                    _l["entity.invalidId", new { entity = "Job Grade" }]
                );
            }
            jobGradeGuid = decrypted.Value;
        }
        else if (input.JobGradeGuid.HasValue && input.JobGradeGuid.Value != Guid.Empty)
        {
            jobGradeGuid = input.JobGradeGuid.Value;
        }

        if (jobGradeGuid.HasValue)
        {
            var jobGrade = await _jobGradeRepository.GetByIdAsync(jobGradeGuid.Value, ct);
            if (jobGrade == null || jobGrade.IsDeleted || jobGrade.TenantId != tenantId)
            {
                return Error.NotFound(ErrorCodes.NotFound, "Job Grade not found.");
            }
        }

        // Direct Manager validation
        Guid? managerGuid = null;
        if (!string.IsNullOrWhiteSpace(input.DirectManagerId))
        {
            var decrypted = _idEncryption.TryDecrypt(input.DirectManagerId);
            if (decrypted is null || decrypted == Guid.Empty)
            {
                return Error.NotFound(
                    ErrorCodes.InvalidId,
                    _l["entity.invalidId", new { entity = _l.Entity("staffMember") }]
                );
            }
            var manager = await _repository.GetByIdAsync(decrypted.Value, ct);
            if (manager == null || manager.IsDeleted || manager.TenantId != tenantId)
            {
                return Error.NotFound(ErrorCodes.NotFound, "Direct manager not found in tenant.");
            }
            managerGuid = decrypted.Value;
        }

        var fullName = string.IsNullOrWhiteSpace(input.FullName)
            ? (
                !string.IsNullOrWhiteSpace(input.FirstName)
                || !string.IsNullOrWhiteSpace(input.LastName)
                    ? $"{input.FirstName} {input.LastName}".Trim()
                    : null
            )
            : input.FullName.Trim();

        var firstName = !string.IsNullOrWhiteSpace(input.FirstName)
            ? input.FirstName.Trim()
            : (fullName ?? string.Empty);
        if (firstName.Length > 200)
            firstName = firstName.Substring(0, 200);

        var lastName = !string.IsNullOrWhiteSpace(input.LastName)
            ? input.LastName.Trim()
            : string.Empty;
        if (lastName.Length > 200)
            lastName = lastName.Substring(0, 200);

        var jobTitle = input.JobTitle;
        if (
            string.IsNullOrWhiteSpace(jobTitle)
            && resolvedJobDef != null
            && !string.IsNullOrWhiteSpace(resolvedJobDef.Title)
        )
        {
            jobTitle = resolvedJobDef.Title;
        }

        var hireDate = (input.HireDate ?? DateTime.UtcNow.Date).Date;

        var normalizedEmail = string.IsNullOrWhiteSpace(input.Email)
            ? null
            : input.Email.Trim();
        var normalizedPhone = EgyptPhoneAndNationalIdValidator.NormalizePhoneOrTrim(input.Phone);

        if (
            normalizedEmail is not null
            && await _repository.ExistsByEmailAsync(tenantId, normalizedEmail, null, ct)
        )
        {
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                "An employee with this email address already exists."
            );
        }

        if (
            normalizedPhone is not null
            && await _repository.ExistsByPhoneAsync(tenantId, normalizedPhone, null, ct)
        )
        {
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                "An employee with this phone number already exists."
            );
        }

        var entity = new StaffMember
        {
            TenantId = tenantId,
            IdentityUserId = identityUserId,
            EmployeeCode = employeeCode,
            FullName = fullName,
            FirstName = firstName,
            LastName = lastName,
            Email = normalizedEmail,
            Phone = normalizedPhone,
            JobTitle = jobTitle?.Trim(),
            HireDate = hireDate,
            HomeBranchId = homeBranchGuid,
            PrimaryDepartmentId = primaryDeptGuid,
            AdditionalDepartmentIds = additionalDeptGuids,
            JobDefinitionId = jobDefGuid,
            JobGradeId = jobGradeGuid,
            DirectManagerId = managerGuid,
            IsActive = input.IsActive,
            ProbationStartDate = input.ProbationStartDate,
            ProbationEndDate = input.ProbationEndDate,
            ProbationOutcome =
                input.ProbationStartDate.HasValue || input.ProbationEndDate.HasValue
                    ? "Pending"
                    : null,
            WorkerCategory = input.WorkerCategory ?? Hrms.Domain.Enums.WorkerCategory.Regular,
            TradeSpecialty = string.IsNullOrWhiteSpace(input.TradeSpecialty)
                ? null
                : input.TradeSpecialty.Trim(),
            SubcontractorName = string.IsNullOrWhiteSpace(input.SubcontractorName)
                ? null
                : input.SubcontractorName.Trim(),
            SubcontractReference = string.IsNullOrWhiteSpace(input.SubcontractReference)
                ? null
                : input.SubcontractReference.Trim(),
            IsSubjectToSocialInsurance = input.IsSubjectToSocialInsurance ?? true,
        };

        await _repository.AddAsync(entity, ct);

        EmploymentLifecycleChange? hireChange = null;
        if (_lifecycleRepository != null)
        {
            var orgParts = new List<string>();
            if (!string.IsNullOrWhiteSpace(homeBranchName))
                orgParts.Add($"Branch: {homeBranchName}");
            if (!string.IsNullOrWhiteSpace(primaryDeptName))
                orgParts.Add($"Dept: {primaryDeptName}");
            var orgSuffix = orgParts.Count > 0 ? $" | {string.Join(", ", orgParts)}" : string.Empty;

            hireChange = new EmploymentLifecycleChange
            {
                TenantId = entity.TenantId,
                StaffMemberId = entity.Id,
                ChangeType = "Hire",
                EffectiveDate = entity.HireDate.Date,
                Reason = string.IsNullOrWhiteSpace(input.HireReason)
                    ? "New hire onboarding"
                    : input.HireReason.Trim(),
                NewHomeBranchId = entity.HomeBranchId,
                NewPrimaryDepartmentId = entity.PrimaryDepartmentId,
                NewJobDefinitionId = entity.JobDefinitionId,
                NewJobGradeId = entity.JobGradeId,
                NewDirectManagerId = entity.DirectManagerId,
                NewSummary =
                    $"Hired as {entity.JobTitle ?? "Unassigned"} ({entity.EmployeeCode}){orgSuffix}",
            };
            await _lifecycleRepository.AddAsync(hireChange, ct);
        }

        return Result.Success(new StaffMemberCreationResult(entity, hireChange));
    }
}
