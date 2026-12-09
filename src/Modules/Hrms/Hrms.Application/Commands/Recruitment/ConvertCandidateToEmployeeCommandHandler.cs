using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Application.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands.Recruitment;

public sealed partial class ConvertCandidateToEmployeeCommandHandler
    : IRequestHandler<ConvertCandidateToEmployeeCommand, Result<ConvertCandidateToEmployeeResponse>>
{
    private readonly ICandidateRepository _candidateRepository;
    private readonly IStaffMemberCreationService _staffCreationService;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public ConvertCandidateToEmployeeCommandHandler(
        ICandidateRepository candidateRepository,
        IStaffMemberCreationService staffCreationService,
        IIdEncryptionService idEncryption,
        IHrmsUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _candidateRepository = candidateRepository;
        _staffCreationService = staffCreationService;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<ConvertCandidateToEmployeeResponse>> Handle(
        ConvertCandidateToEmployeeCommand request,
        CancellationToken ct
    )
    {
        var candidateId = _idEncryption.TryDecrypt(request.CandidateId);
        if (candidateId is null || candidateId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = "Candidate" }]
            );
        }

        // Read-only detail lookup avoids tracking Candidate so the atomic ExecuteUpdateAsync
        // in TryMarkConvertedAsync cannot be overwritten by EF change tracking.
        var candidate = await _candidateRepository.GetDetailedByIdAsync(candidateId.Value, ct)
            ?? await _candidateRepository.GetByIdAsync(candidateId.Value, ct);
        if (candidate == null || candidate.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Candidate not found.");
        }

        if (_currentUser.TenantId.HasValue)
        {
            var tenantError = HrmsBranchScopeHelper.VerifyTenantOwnership(
                _currentUser,
                candidate.TenantId
            );
            if (tenantError is not null)
            {
                return Error.Forbidden(tenantError.Code, tenantError.Message);
            }
        }
        else if (!_currentUser.IsSuperAdmin || _currentUser.IsPersonalAccessToken)
        {
            return Error.Forbidden(ErrorCodes.TenantAccessDenied, "Cross-tenant access forbidden.");
        }

        if (!candidate.TenantId.HasValue)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        if (
            !await HrmsBranchScopeHelper.CanAccessStaffBranchAsync(
                _scopeResolver,
                _currentUser,
                candidate.IntendedBranchId,
                ct,
                candidate.TenantId
            )
        )
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "Operational branch scope denies converting this candidate."
            );
        }

        if (candidate.ConvertedStaffMemberId.HasValue)
        {
            return Error.Conflict(
                "CandidateAlreadyConverted",
                "Candidate has already been converted to an employee."
            );
        }

        if (candidate.Status != CandidateStatus.Accepted)
        {
            return Error.Validation(
                "CandidateNotAccepted",
                $"Only candidates in 'Accepted' status can be converted to an employee (current status: '{candidate.Status}')."
            );
        }

        var targetBranchResult = await ValidateAndResolveTargetBranchAsync(
            request.HomeBranchId,
            candidate,
            ct
        );
        if (targetBranchResult.IsFailure)
        {
            return targetBranchResult.Error;
        }
        var (effectiveBranchId, effectiveBranchGuid) = targetBranchResult.Value;

        var effectiveDeptId = string.IsNullOrWhiteSpace(request.PrimaryDepartmentId)
            ? null
            : request.PrimaryDepartmentId;
        var effectiveDeptGuid = effectiveDeptId is null ? candidate.IntendedDepartmentId : null;

        var effectiveJobDefId = string.IsNullOrWhiteSpace(request.JobDefinitionId)
            ? null
            : request.JobDefinitionId;
        var effectiveJobDefGuid = effectiveJobDefId is null ? candidate.JobDefinitionId : null;

        var effectiveJobGradeId = string.IsNullOrWhiteSpace(request.JobGradeId)
            ? null
            : request.JobGradeId;
        var effectiveJobGradeGuid = effectiveJobGradeId is null ? candidate.JobGradeId : null;

        var convertedAtUtc = DateTime.UtcNow;

        try
        {
            return await _unitOfWork.ExecuteInTransactionAsync<
                Result<ConvertCandidateToEmployeeResponse>
            >(
                async innerCt =>
                {
                    // Never create an Identity user or auto-grant roles during candidate conversion.
                    var creationResult = await _staffCreationService.CreateAsync(
                        new StaffMemberCreationInput(
                            TenantId: candidate.TenantId.Value,
                            IdentityUserId: null,
                            FirstName: request.FirstName,
                            LastName: request.LastName,
                            Email: !string.IsNullOrWhiteSpace(request.Email)
                                ? request.Email
                                : candidate.Email,
                            Phone: !string.IsNullOrWhiteSpace(request.Phone)
                                ? request.Phone
                                : candidate.Phone,
                            JobTitle: !string.IsNullOrWhiteSpace(request.JobTitle)
                                ? request.JobTitle
                                : candidate.AppliedJobTitle,
                            EmployeeCode: request.EmployeeCode,
                            HireDate: request.HireDate ?? convertedAtUtc.Date,
                            HomeBranchId: effectiveBranchId,
                            HomeBranchGuid: effectiveBranchGuid,
                            PrimaryDepartmentId: effectiveDeptId,
                            PrimaryDepartmentGuid: effectiveDeptGuid,
                            AdditionalDepartmentIds: request.AdditionalDepartmentIds,
                            JobDefinitionId: effectiveJobDefId,
                            JobDefinitionGuid: effectiveJobDefGuid,
                            JobGradeId: effectiveJobGradeId,
                            JobGradeGuid: effectiveJobGradeGuid,
                            DirectManagerId: request.DirectManagerId,
                            IsActive: request.IsActive,
                            ProbationStartDate: request.ProbationStartDate,
                            ProbationEndDate: request.ProbationEndDate,
                            FullName: !string.IsNullOrWhiteSpace(request.FullName)
                                ? request.FullName
                                : candidate.FullName,
                            HireReason: $"Converted from recruitment candidate {candidate.CandidateCode}"
                        ),
                        innerCt
                    );

                    if (creationResult.IsFailure)
                    {
                        return creationResult.Error;
                    }

                    var createdStaff = creationResult.Value.StaffMember;

                    await _unitOfWork.SaveChangesAsync(innerCt);

                    var marked = await _candidateRepository.TryMarkConvertedAsync(
                        candidate.Id,
                        candidate.TenantId.Value,
                        createdStaff.Id,
                        _currentUser.Id,
                        convertedAtUtc,
                        innerCt
                    );

                    if (!marked)
                    {
                        return Error.Conflict(
                            "CandidateAlreadyConverted",
                            "Candidate has already been converted to an employee."
                        );
                    }

                    await _candidateRepository.AddActivityAsync(
                        new CandidateActivity
                        {
                            Id = Guid.NewGuid(),
                            TenantId = candidate.TenantId.Value,
                            CandidateId = candidate.Id,
                            ActivityType = "ConvertedToEmployee",
                            PreviousStatus = candidate.Status,
                            NewStatus = candidate.Status,
                            Summary =
                                $"Converted to employee {createdStaff.EmployeeCode} (Hire Date: {createdStaff.HireDate:yyyy-MM-dd}, Status: {createdStaff.Status}).",
                            PerformedByUserId = _currentUser.Id,
                            PerformedByName = _currentUser.Username,
                            OccurredAtUtc = convertedAtUtc,
                        },
                        innerCt
                    );

                    return new ConvertCandidateToEmployeeResponse(
                        CandidateId: _idEncryption.Encrypt(candidate.Id),
                        StaffMemberId: _idEncryption.Encrypt(createdStaff.Id),
                        EmployeeCode: createdStaff.EmployeeCode,
                        HireDate: createdStaff.HireDate,
                        LifecycleStatus: createdStaff.Status
                    );
                },
                ct
            );
        }
        catch (Exception ex) when (IsUniqueConstraintViolation(ex))
        {
            var latest = await _candidateRepository.GetDetailedByIdAsync(
                candidate.Id,
                CancellationToken.None
            );
            if (latest?.ConvertedStaffMemberId.HasValue == true)
            {
                return Error.Conflict(
                    "CandidateAlreadyConverted",
                    "Candidate has already been converted to an employee."
                );
            }

            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                "Concurrent conversion conflict occurred. Please retry."
            );
        }
    }
}
