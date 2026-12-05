using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Services;

internal sealed record ValidatedCandidateReferences(
    Guid? IntendedBranchId,
    Guid? IntendedDepartmentId,
    Guid? JobDefinitionId,
    string? ResolvedJobTitle,
    Guid? JobGradeId
);

/// <summary>
/// Shared reference and state-transition helpers for recruitment handlers.
/// </summary>
internal static class CandidateReferenceValidationHelper
{
    public static async Task<Result<ValidatedCandidateReferences>> ValidateReferencesAsync(
        Guid tenantId,
        string? intendedBranchId,
        string? intendedDepartmentId,
        string? jobDefinitionId,
        string? appliedJobTitle,
        string? jobGradeId,
        IIdEncryptionService idEncryption,
        IBranchReader branchReader,
        IDepartmentReader departmentReader,
        IJobDefinitionRepository jobDefinitionRepository,
        IJobGradeRepository jobGradeRepository,
        ILocalizer localizer,
        CancellationToken ct
    )
    {
        Guid? branchGuid = null;
        if (!string.IsNullOrWhiteSpace(intendedBranchId))
        {
            var decrypted = idEncryption.TryDecrypt(intendedBranchId);
            if (decrypted is null || decrypted == Guid.Empty)
            {
                return Error.NotFound(
                    ErrorCodes.InvalidId,
                    localizer["entity.invalidId", new { entity = "Branch" }]
                );
            }

            var branchResult = await branchReader.GetByIdAsync(tenantId, decrypted.Value, ct);
            if (branchResult.IsFailure)
            {
                return Error.NotFound(ErrorCodes.NotFound, "Intended branch not found in tenant.");
            }
            if (!branchResult.Value.IsActive)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Cannot assign candidate to an inactive branch."
                );
            }

            branchGuid = decrypted.Value;
        }

        Guid? departmentGuid = null;
        if (!string.IsNullOrWhiteSpace(intendedDepartmentId))
        {
            if (!branchGuid.HasValue)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Intended branch is required when assigning an intended department."
                );
            }

            var decrypted = idEncryption.TryDecrypt(intendedDepartmentId);
            if (decrypted is null || decrypted == Guid.Empty)
            {
                return Error.NotFound(
                    ErrorCodes.InvalidId,
                    localizer["entity.invalidId", new { entity = "Department" }]
                );
            }

            var deptResult = await departmentReader.GetByIdAsync(tenantId, decrypted.Value, ct);
            if (deptResult.IsFailure)
            {
                return Error.NotFound(
                    ErrorCodes.NotFound,
                    "Intended department not found in tenant."
                );
            }
            if (!deptResult.Value.IsActive)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Cannot assign candidate to an inactive department."
                );
            }
            if (deptResult.Value.BranchId != branchGuid.Value)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Intended department must belong to the selected intended branch."
                );
            }

            departmentGuid = decrypted.Value;
        }

        Guid? jobDefGuid = null;
        var resolvedJobTitle = string.IsNullOrWhiteSpace(appliedJobTitle)
            ? null
            : appliedJobTitle.Trim();
        if (!string.IsNullOrWhiteSpace(jobDefinitionId))
        {
            var decrypted = idEncryption.TryDecrypt(jobDefinitionId);
            if (decrypted is null || decrypted == Guid.Empty)
            {
                return Error.NotFound(
                    ErrorCodes.InvalidId,
                    localizer["entity.invalidId", new { entity = "Job Position" }]
                );
            }

            var jobDef = await jobDefinitionRepository.GetByIdAsync(decrypted.Value, ct);
            if (jobDef == null || jobDef.IsDeleted || jobDef.TenantId != tenantId)
            {
                return Error.NotFound(ErrorCodes.NotFound, "Job Position not found.");
            }

            jobDefGuid = decrypted.Value;
        }

        Guid? jobGradeGuid = null;
        if (!string.IsNullOrWhiteSpace(jobGradeId))
        {
            var decrypted = idEncryption.TryDecrypt(jobGradeId);
            if (decrypted is null || decrypted == Guid.Empty)
            {
                return Error.NotFound(
                    ErrorCodes.InvalidId,
                    localizer["entity.invalidId", new { entity = "Job Grade" }]
                );
            }

            var jobGrade = await jobGradeRepository.GetByIdAsync(decrypted.Value, ct);
            if (jobGrade == null || jobGrade.IsDeleted || jobGrade.TenantId != tenantId)
            {
                return Error.NotFound(ErrorCodes.NotFound, "Job Grade not found.");
            }

            jobGradeGuid = decrypted.Value;
        }

        return Result.Success(
            new ValidatedCandidateReferences(
                branchGuid,
                departmentGuid,
                jobDefGuid,
                resolvedJobTitle,
                jobGradeGuid
            )
        );
    }

    public static bool IsAllowedStatusTransition(CandidateStatus from, CandidateStatus to) =>
        from switch
        {
            CandidateStatus.New => to
                is CandidateStatus.Screening
                    or CandidateStatus.InterviewScheduled
                    or CandidateStatus.Rejected
                    or CandidateStatus.Withdrawn,
            CandidateStatus.Screening => to
                is CandidateStatus.InterviewScheduled
                    or CandidateStatus.Interviewed
                    or CandidateStatus.Accepted
                    or CandidateStatus.Rejected
                    or CandidateStatus.Withdrawn,
            CandidateStatus.InterviewScheduled => to
                is CandidateStatus.Interviewed
                    or CandidateStatus.InterviewScheduled
                    or CandidateStatus.Rejected
                    or CandidateStatus.Withdrawn,
            CandidateStatus.Interviewed => to
                is CandidateStatus.InterviewScheduled
                    or CandidateStatus.Accepted
                    or CandidateStatus.Rejected
                    or CandidateStatus.Withdrawn,
            CandidateStatus.Accepted => to is CandidateStatus.Rejected or CandidateStatus.Withdrawn,
            CandidateStatus.Rejected => to is CandidateStatus.Screening,
            CandidateStatus.Withdrawn => to is CandidateStatus.Screening,
            _ => false,
        };

    public static bool IsValidPhone(string? phone) =>
        Core.Domain.Utilities.EgyptPhoneAndNationalIdValidator.IsValidPhone(phone);
}
