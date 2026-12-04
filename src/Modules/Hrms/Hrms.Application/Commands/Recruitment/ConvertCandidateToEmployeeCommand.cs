using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.Localization;
using FluentValidation;
using Hrms.Application.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands.Recruitment;

// ═══════════════════════════════════════════════════════════════════════════
//  Convert Accepted Candidate to Employee
// ═══════════════════════════════════════════════════════════════════════════

public sealed record ConvertCandidateToEmployeeCommand(
    string CandidateId,
    string? EmployeeCode = null,
    string? FullName = null,
    string? FirstName = null,
    string? LastName = null,
    string? Email = null,
    string? Phone = null,
    string? JobTitle = null,
    DateTime? HireDate = null,
    string? HomeBranchId = null,
    string? PrimaryDepartmentId = null,
    List<string>? AdditionalDepartmentIds = null,
    string? JobDefinitionId = null,
    string? JobGradeId = null,
    string? DirectManagerId = null,
    DateTime? ProbationStartDate = null,
    DateTime? ProbationEndDate = null,
    bool IsActive = true
)
    : ICommand<ConvertCandidateToEmployeeResponse>,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["Candidates:", "StaffMembers:"];
}

public sealed class ConvertCandidateToEmployeeCommandValidator
    : AbstractValidator<ConvertCandidateToEmployeeCommand>
{
    public ConvertCandidateToEmployeeCommandValidator()
    {
        RuleFor(x => x.CandidateId).NotEmpty().WithMessage("Candidate ID is required.");
        RuleFor(x => x.FullName)
            .MaximumLength(300)
            .When(x => !string.IsNullOrWhiteSpace(x.FullName));
        RuleFor(x => x.FirstName)
            .MaximumLength(200)
            .When(x => !string.IsNullOrWhiteSpace(x.FirstName));
        RuleFor(x => x.LastName)
            .MaximumLength(200)
            .When(x => !string.IsNullOrWhiteSpace(x.LastName));
        RuleFor(x => x.Email)
            .EmailAddress()
            .WithMessage("Invalid email address format.")
            .MaximumLength(320)
            .When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.Phone)
            .MaximumLength(50)
            .Must(CandidateReferenceValidationHelper.IsValidPhone)
            .WithMessage(
                "Invalid phone number. Egyptian mobiles must be 11 digits starting with 010, 011, 012, or 015 (or +201...); international numbers must use a valid country code."
            )
            .When(x => !string.IsNullOrEmpty(x.Phone));
        RuleFor(x => x.JobTitle)
            .MaximumLength(200)
            .When(x => !string.IsNullOrWhiteSpace(x.JobTitle));
        RuleFor(x => x.EmployeeCode)
            .Matches(@"^[A-Za-z0-9\-_]{3,30}$")
            .WithMessage(
                "Employee Code must be 3-30 alphanumeric characters, dashes, or underscores."
            )
            .When(x => !string.IsNullOrWhiteSpace(x.EmployeeCode));
        When(
            x => x.ProbationStartDate.HasValue && x.ProbationEndDate.HasValue,
            () =>
            {
                RuleFor(x => x.ProbationEndDate!.Value)
                    .GreaterThanOrEqualTo(x => x.ProbationStartDate!.Value)
                    .WithMessage("Probation end date must be on or after probation start date.");
            }
        );
    }
}

public sealed class ConvertCandidateToEmployeeCommandHandler
    : IRequestHandler<ConvertCandidateToEmployeeCommand, Result<ConvertCandidateToEmployeeResponse>>
{
    private readonly ICandidateRepository _candidateRepository;
    private readonly IStaffMemberCreationService _staffCreationService;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;

    public ConvertCandidateToEmployeeCommandHandler(
        ICandidateRepository candidateRepository,
        IStaffMemberCreationService staffCreationService,
        IIdEncryptionService idEncryption,
        IHrmsUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser
    )
    {
        _candidateRepository = candidateRepository;
        _staffCreationService = staffCreationService;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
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
        var candidate =
            await _candidateRepository.GetDetailedByIdAsync(candidateId.Value, ct)
            ?? await _candidateRepository.GetByIdAsync(candidateId.Value, ct);
        if (candidate == null || candidate.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Candidate not found.");
        }

        if (_currentUser.TenantId.HasValue)
        {
            if (candidate.TenantId != _currentUser.TenantId)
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

        if (!candidate.TenantId.HasValue)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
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

        var effectiveBranchId = string.IsNullOrWhiteSpace(request.HomeBranchId)
            ? null
            : request.HomeBranchId;
        var effectiveBranchGuid = effectiveBranchId is null ? candidate.IntendedBranchId : null;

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

    private static bool IsUniqueConstraintViolation(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            var sqlState = current.GetType().GetProperty("SqlState")?.GetValue(current)?.ToString();
            if (sqlState is "23505" or "2601" or "2627")
            {
                return true;
            }

            var message = current.Message;
            if (
                !string.IsNullOrEmpty(message)
                && (
                    message.Contains("duplicate key", StringComparison.OrdinalIgnoreCase)
                    || message.Contains("unique constraint", StringComparison.OrdinalIgnoreCase)
                    || message.Contains("ORA-00001", StringComparison.OrdinalIgnoreCase)
                )
            )
            {
                return true;
            }
        }

        return false;
    }
}
