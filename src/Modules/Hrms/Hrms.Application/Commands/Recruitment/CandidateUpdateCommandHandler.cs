using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.Localization;
using FluentValidation;
using Hrms.Application.Abstractions;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands.Recruitment;

// ═══════════════════════════════════════════════════════════════════════════
//  Update Candidate
// ═══════════════════════════════════════════════════════════════════════════

public sealed record UpdateCandidateCommand(
    string Id,
    string FullName,
    string? Email = null,
    string? Phone = null,
    string? JobDefinitionId = null,
    string? AppliedJobTitle = null,
    string? JobGradeId = null,
    string? IntendedBranchId = null,
    string? IntendedDepartmentId = null,
    DateTime? ApplicationDate = null,
    string? Source = null,
    string? Notes = null,
    byte[]? RowVersion = null
) : ICommand, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["Candidates:"];
}

public sealed class UpdateCandidateCommandValidator : AbstractValidator<UpdateCandidateCommand>
{
    public UpdateCandidateCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty().WithMessage("Candidate ID is required.");

        RuleFor(x => x.FullName)
            .NotEmpty()
            .WithMessage("Candidate full name is required.")
            .MaximumLength(300)
            .WithMessage("Full name cannot exceed 300 characters.");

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

        RuleFor(x => x.AppliedJobTitle)
            .MaximumLength(200)
            .When(x => !string.IsNullOrWhiteSpace(x.AppliedJobTitle));

        RuleFor(x => x.Source).MaximumLength(100).When(x => !string.IsNullOrWhiteSpace(x.Source));

        RuleFor(x => x.Notes).MaximumLength(2000).When(x => !string.IsNullOrWhiteSpace(x.Notes));
    }
}

public sealed class UpdateCandidateCommandHandler : IRequestHandler<UpdateCandidateCommand, Result>
{
    private readonly ICandidateRepository _candidateRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly IBranchReader _branchReader;
    private readonly IDepartmentReader _departmentReader;
    private readonly IJobDefinitionRepository _jobDefinitionRepository;
    private readonly IJobGradeRepository _jobGradeRepository;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public UpdateCandidateCommandHandler(
        ICandidateRepository candidateRepository,
        IIdEncryptionService idEncryption,
        IHrmsUnitOfWork unitOfWork,
        IBranchReader branchReader,
        IDepartmentReader departmentReader,
        IJobDefinitionRepository jobDefinitionRepository,
        IJobGradeRepository jobGradeRepository,
        ILocalizer localizer,
        ICurrentUser currentUser,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _candidateRepository = candidateRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _branchReader = branchReader;
        _departmentReader = departmentReader;
        _jobDefinitionRepository = jobDefinitionRepository;
        _jobGradeRepository = jobGradeRepository;
        _l = localizer;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result> Handle(UpdateCandidateCommand request, CancellationToken ct)
    {
        var id = _idEncryption.TryDecrypt(request.Id);
        if (id is null || id == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = "Candidate" }]
            );
        }

        var candidate = await _candidateRepository.GetByIdAsync(id.Value, ct);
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
                "Operational branch scope denies accessing this candidate."
            );
        }

        if (candidate!.ConvertedStaffMemberId.HasValue)
        {
            return Error.Conflict(
                "CandidateAlreadyConverted",
                "Cannot modify candidate profile after conversion to an employee."
            );
        }

        if (
            request.RowVersion is not null
            && (
                candidate.RowVersion is null
                || !candidate.RowVersion.AsSpan().SequenceEqual(request.RowVersion)
            )
        )
        {
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                "The candidate record was modified by another user. Reload and retry."
            );
        }

        var tenantId = HrmsBranchScopeHelper.ResolveEffectiveTenantId(
            _currentUser,
            candidate.TenantId
        );
        if (!tenantId.HasValue)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        var refsResult = await CandidateReferenceValidationHelper.ValidateReferencesAsync(
            tenantId.Value,
            request.IntendedBranchId,
            request.IntendedDepartmentId,
            request.JobDefinitionId,
            request.AppliedJobTitle,
            request.JobGradeId,
            _idEncryption,
            _branchReader,
            _departmentReader,
            _jobDefinitionRepository,
            _jobGradeRepository,
            _l,
            ct
        );

        if (refsResult.IsFailure)
        {
            return refsResult.Error;
        }

        var refs = refsResult.Value;
        if (
            !await HrmsBranchScopeHelper.CanAccessStaffBranchAsync(
                _scopeResolver,
                _currentUser,
                refs.IntendedBranchId,
                ct,
                tenantId.Value
            )
        )
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "Operational branch scope denies assigning this candidate to the target branch."
            );
        }

        candidate.FullName = request.FullName.Trim();
        candidate.Email = request.Email?.Trim();
        candidate.Phone =
            Core.Domain.Utilities.EgyptPhoneAndNationalIdValidator.NormalizePhoneOrTrim(
                request.Phone
            );
        candidate.JobDefinitionId = refs.JobDefinitionId;
        candidate.AppliedJobTitle = refs.ResolvedJobTitle;
        candidate.JobGradeId = refs.JobGradeId;
        candidate.IntendedBranchId = refs.IntendedBranchId;
        candidate.IntendedDepartmentId = refs.IntendedDepartmentId;
        if (request.ApplicationDate.HasValue)
        {
            candidate.ApplicationDate = request.ApplicationDate.Value.Date;
        }
        candidate.Source = request.Source?.Trim();
        candidate.Notes = request.Notes?.Trim();
        candidate.AdvanceRowVersion();

        await _candidateRepository.AddActivityAsync(
            new CandidateActivity
            {
                Id = Guid.NewGuid(),
                TenantId = candidate.TenantId,
                CandidateId = candidate.Id,
                ActivityType = "ProfileUpdated",
                PreviousStatus = candidate.Status,
                NewStatus = candidate.Status,
                Summary = $"Candidate profile updated for {candidate.FullName}.",
                PerformedByUserId = _currentUser.Id,
                PerformedByName = _currentUser.Username,
                OccurredAtUtc = DateTime.UtcNow,
            },
            ct
        );

        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
