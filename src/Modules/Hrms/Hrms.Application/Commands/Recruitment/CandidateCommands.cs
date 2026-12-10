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
//  Create Candidate
// ═══════════════════════════════════════════════════════════════════════════

public sealed record CreateCandidateCommand(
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
    string? Notes = null
) : ICommand<string>, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["Candidates:"];
}

public sealed class CreateCandidateCommandValidator : AbstractValidator<CreateCandidateCommand>
{
    public CreateCandidateCommandValidator()
    {
        RuleFor(x => x.FullName)
            .NotEmpty()
            .WithMessage("Candidate full name is required.")
            .MaximumLength(300)
            .WithMessage("Full name cannot exceed 300 characters.");

        RuleFor(x => x.Email)
            .EmailAddress()
            .WithMessage("Invalid email address format.")
            .MaximumLength(320)
            .WithMessage("Email cannot exceed 320 characters.")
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

public sealed class CreateCandidateCommandHandler
    : IRequestHandler<CreateCandidateCommand, Result<string>>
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

    public CreateCandidateCommandHandler(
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

    public async Task<Result<string>> Handle(CreateCandidateCommand request, CancellationToken ct)
    {
        var tenantResult = HrmsBranchScopeHelper.RequireTenantContext(_currentUser);
        if (tenantResult.IsFailure)
        {
            return tenantResult.Error;
        }
        var tenantId = tenantResult.Value;

        var refsResult = await CandidateReferenceValidationHelper.ValidateReferencesAsync(
            tenantId,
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
                tenantId
            )
        )
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "Operational branch scope denies creating a candidate in the target branch."
            );
        }

        var candidateCode = await _candidateRepository.GetNextCandidateCodeAsync(tenantId, ct);
        var nowUtc = DateTime.UtcNow;

        var candidate = new Candidate
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            CandidateCode = candidateCode,
            FullName = request.FullName.Trim(),
            Email = request.Email?.Trim(),
            Phone = Core.Domain.Utilities.EgyptPhoneAndNationalIdValidator.NormalizePhoneOrTrim(
                request.Phone
            ),
            JobDefinitionId = refs.JobDefinitionId,
            AppliedJobTitle = refs.ResolvedJobTitle,
            JobGradeId = refs.JobGradeId,
            IntendedBranchId = refs.IntendedBranchId,
            IntendedDepartmentId = refs.IntendedDepartmentId,
            ApplicationDate = (request.ApplicationDate ?? nowUtc.Date).Date,
            Source = request.Source?.Trim(),
            Status = CandidateStatus.New,
            Notes = request.Notes?.Trim(),
        };

        await _candidateRepository.AddAsync(candidate, ct);

        await _candidateRepository.AddActivityAsync(
            new CandidateActivity
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                CandidateId = candidate.Id,
                ActivityType = "Created",
                PreviousStatus = null,
                NewStatus = CandidateStatus.New,
                Summary =
                    $"Candidate {candidate.FullName} ({candidate.CandidateCode}) added to recruitment pipeline.",
                PerformedByUserId = _currentUser.Id,
                PerformedByName = _currentUser.Username,
                OccurredAtUtc = nowUtc,
            },
            ct
        );

        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(candidate.Id);
    }
}
