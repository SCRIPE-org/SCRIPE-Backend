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

public sealed class EvaluateProbationCommandHandler
    : IRequestHandler<EvaluateProbationCommand, Result>
{
    private readonly IStaffMemberRepository _repository;
    private readonly IEmploymentLifecycleChangeRepository _lifecycleRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public EvaluateProbationCommandHandler(
        IStaffMemberRepository repository,
        IEmploymentLifecycleChangeRepository lifecycleRepository,
        IIdEncryptionService idEncryption,
        IHrmsUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _repository = repository;
        _lifecycleRepository = lifecycleRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result> Handle(EvaluateProbationCommand request, CancellationToken ct)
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

        var accessError = await HrmsBranchScopeHelper.EnsureCanAccessLoadedStaffAsync(
            entity,
            _scopeResolver,
            _currentUser,
            ct,
            "Operational branch scope denies evaluating this staff member's probation."
        );
        if (accessError is not null)
        {
            return accessError;
        }

        var prevOutcome = entity.ProbationOutcome;
        var prevEndDate = entity.ProbationEndDate;

        entity.ProbationOutcome = request.Outcome;
        entity.ProbationNotes = request.Notes;

        if (
            string.Equals(request.Outcome, "Extended", StringComparison.OrdinalIgnoreCase)
            && request.NewProbationEndDate.HasValue
        )
        {
            entity.ProbationEndDate = request.NewProbationEndDate.Value.Date;
        }

        var change = new EmploymentLifecycleChange
        {
            TenantId = entity.TenantId,
            StaffMemberId = entity.Id,
            ChangeType = "ProbationEvaluation",
            EffectiveDate = DateTime.UtcNow.Date,
            Reason = $"Outcome: {request.Outcome}",
            Notes = request.Notes,
            PreviousSummary =
                $"Outcome: {prevOutcome ?? "Pending"}, End: {prevEndDate?.ToString("yyyy-MM-dd") ?? "None"}",
            NewSummary =
                $"Outcome: {entity.ProbationOutcome}, End: {entity.ProbationEndDate?.ToString("yyyy-MM-dd") ?? "None"}",
        };

        await _lifecycleRepository.AddAsync(change, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
