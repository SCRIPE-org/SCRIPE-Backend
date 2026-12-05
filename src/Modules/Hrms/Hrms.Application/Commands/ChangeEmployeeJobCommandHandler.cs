using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Hrms.Application.Abstractions;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands;

public sealed class ChangeEmployeeJobCommandHandler
    : IRequestHandler<ChangeEmployeeJobCommand, Result>
{
    private readonly IStaffMemberRepository _repository;
    private readonly IEmploymentLifecycleChangeRepository _lifecycleRepository;
    private readonly IJobDefinitionRepository _jobDefinitionRepository;
    private readonly IJobGradeRepository _jobGradeRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;

    public ChangeEmployeeJobCommandHandler(
        IStaffMemberRepository repository,
        IEmploymentLifecycleChangeRepository lifecycleRepository,
        IJobDefinitionRepository jobDefinitionRepository,
        IJobGradeRepository jobGradeRepository,
        IIdEncryptionService idEncryption,
        IHrmsUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser
    )
    {
        _repository = repository;
        _lifecycleRepository = lifecycleRepository;
        _jobDefinitionRepository = jobDefinitionRepository;
        _jobGradeRepository = jobGradeRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
    }

    public async Task<Result> Handle(ChangeEmployeeJobCommand request, CancellationToken ct)
    {
        var staffId = _idEncryption.TryDecrypt(request.StaffMemberId);
        if (staffId is null || staffId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("staffMember") }]
            );
        }

        var entity = await _repository.GetByIdAsync(staffId.Value, ct);
        if (entity is null || entity.IsDeleted)
        {
            return Error.NotFound(
                ErrorCodes.NotFound,
                _l["entity.notFound", new { entity = _l.Entity("staffMember") }]
            );
        }

        var tenantId = _currentUser.TenantId;
        if (
            tenantId.HasValue
            && entity.TenantId.HasValue
            && entity.TenantId.Value != tenantId.Value
        )
        {
            return Error.Forbidden(ErrorCodes.TenantAccessDenied, "Cross-tenant access forbidden.");
        }

        // Validate Job Definition
        Guid? newJobDefGuid = null;
        string resolvedTitle = request.NewJobTitle ?? entity.JobTitle ?? string.Empty;
        if (!string.IsNullOrWhiteSpace(request.NewJobDefinitionId))
        {
            var decJob = _idEncryption.TryDecrypt(request.NewJobDefinitionId);
            if (decJob is null || decJob == Guid.Empty)
            {
                return Error.Validation(ErrorCodes.ValidationFailed, "Invalid job position ID.");
            }

            var jobDef = await _jobDefinitionRepository.GetByIdAsync(decJob.Value, ct);
            if (
                jobDef == null
                || jobDef.IsDeleted
                || (tenantId.HasValue && jobDef.TenantId != tenantId.Value)
            )
            {
                return Error.NotFound(
                    ErrorCodes.NotFound,
                    "Job position definition not found in tenant."
                );
            }

            newJobDefGuid = decJob.Value;
            if (string.IsNullOrWhiteSpace(request.NewJobTitle))
            {
                resolvedTitle = jobDef.Title;
            }
        }

        // Validate Job Grade
        Guid? newJobGradeGuid = null;
        if (!string.IsNullOrWhiteSpace(request.NewJobGradeId))
        {
            var decGrade = _idEncryption.TryDecrypt(request.NewJobGradeId);
            if (decGrade is null || decGrade == Guid.Empty)
            {
                return Error.Validation(ErrorCodes.ValidationFailed, "Invalid job grade ID.");
            }

            var jobGrade = await _jobGradeRepository.GetByIdAsync(decGrade.Value, ct);
            if (
                jobGrade == null
                || jobGrade.IsDeleted
                || (tenantId.HasValue && jobGrade.TenantId != tenantId.Value)
            )
            {
                return Error.NotFound(
                    ErrorCodes.NotFound,
                    "Job grade definition not found in tenant."
                );
            }

            newJobGradeGuid = decGrade.Value;
        }

        var prevJobDef = entity.JobDefinitionId;
        var prevJobGrade = entity.JobGradeId;
        var prevTitle = entity.JobTitle;

        // Apply changes
        entity.JobDefinitionId = newJobDefGuid;
        entity.JobGradeId = newJobGradeGuid;
        entity.JobTitle = resolvedTitle;

        var changeType = request.IsPromotion ? "Promotion" : "JobChange";

        var change = new EmploymentLifecycleChange
        {
            TenantId = entity.TenantId,
            StaffMemberId = entity.Id,
            ChangeType = changeType,
            EffectiveDate = request.EffectiveDate.Date,
            Reason = request.Reason,
            Notes = request.Notes,
            PreviousJobDefinitionId = prevJobDef,
            NewJobDefinitionId = newJobDefGuid,
            PreviousJobGradeId = prevJobGrade,
            NewJobGradeId = newJobGradeGuid,
            PreviousSummary =
                $"Title: {prevTitle ?? "None"}, Grade: {prevJobGrade?.ToString() ?? "None"}",
            NewSummary = $"Title: {resolvedTitle}, Grade: {newJobGradeGuid?.ToString() ?? "None"}",
        };

        await _lifecycleRepository.AddAsync(change, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
