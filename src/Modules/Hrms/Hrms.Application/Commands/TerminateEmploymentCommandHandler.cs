using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Hrms.Application.Abstractions;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands;

public sealed class TerminateEmploymentCommandHandler
    : IRequestHandler<TerminateEmploymentCommand, Result>
{
    private readonly IStaffMemberRepository _repository;
    private readonly IEmploymentLifecycleChangeRepository _lifecycleRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;

    public TerminateEmploymentCommandHandler(
        IStaffMemberRepository repository,
        IEmploymentLifecycleChangeRepository lifecycleRepository,
        IIdEncryptionService idEncryption,
        IHrmsUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser
    )
    {
        _repository = repository;
        _lifecycleRepository = lifecycleRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
    }

    public async Task<Result> Handle(TerminateEmploymentCommand request, CancellationToken ct)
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

        var prevEndDate = entity.EndDate;
        var prevIsActive = entity.IsActive;

        entity.EndDate = request.EndDate.Date;
        entity.TerminationReason = request.TerminationReason;
        entity.TerminationNotes = request.TerminationNotes;
        entity.IsActive = false; // Explicit termination revokes active status

        var change = new EmploymentLifecycleChange
        {
            TenantId = entity.TenantId,
            StaffMemberId = entity.Id,
            ChangeType = "Termination",
            EffectiveDate = request.EndDate.Date,
            Reason = request.TerminationReason,
            Notes = request.TerminationNotes,
            PreviousEndDate = prevEndDate,
            NewEndDate = entity.EndDate,
            PreviousSummary =
                $"Active: {prevIsActive}, End: {prevEndDate?.ToString("yyyy-MM-dd") ?? "None"}",
            NewSummary =
                $"Terminated: {request.TerminationReason}, End: {entity.EndDate.Value:yyyy-MM-dd}",
        };

        await _lifecycleRepository.AddAsync(change, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
