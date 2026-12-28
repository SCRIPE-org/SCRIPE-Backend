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

public sealed class ChangeEmployeeManagerCommandHandler
    : IRequestHandler<ChangeEmployeeManagerCommand, Result>
{
    private readonly IStaffMemberRepository _repository;
    private readonly IEmploymentLifecycleChangeRepository _lifecycleRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public ChangeEmployeeManagerCommandHandler(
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

    public async Task<Result> Handle(ChangeEmployeeManagerCommand request, CancellationToken ct)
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
            "Operational branch scope denies changing this staff member's manager."
        );
        if (accessError is not null)
        {
            return accessError;
        }

        if (!entity.IsActive)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Cannot change direct manager for an inactive or terminated staff member."
            );
        }

        var tenantId = HrmsBranchScopeHelper.ResolveEffectiveTenantId(
            _currentUser,
            entity.TenantId
        );

        Guid? newManagerGuid = null;
        string? newManagerName = null;
        if (!string.IsNullOrWhiteSpace(request.NewDirectManagerId))
        {
            var decMgr = _idEncryption.TryDecrypt(request.NewDirectManagerId);
            if (decMgr is null || decMgr == Guid.Empty)
            {
                return Error.Validation(ErrorCodes.ValidationFailed, "Invalid manager ID.");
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
            if (!manager.IsActive)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "An inactive or terminated employee cannot be assigned as direct manager."
                );
            }

            newManagerGuid = decMgr.Value;
            newManagerName = !string.IsNullOrWhiteSpace(manager.FullName)
                ? manager.FullName
                : $"{manager.FirstName} {manager.LastName}".Trim();
        }

        var prevManager = entity.DirectManagerId;
        string? prevManagerName = null;
        if (prevManager.HasValue)
        {
            var prevMgrEntity = await _repository.GetByIdAsync(prevManager.Value, ct);
            if (prevMgrEntity is not null)
            {
                prevManagerName = !string.IsNullOrWhiteSpace(prevMgrEntity.FullName)
                    ? prevMgrEntity.FullName
                    : $"{prevMgrEntity.FirstName} {prevMgrEntity.LastName}".Trim();
            }
        }
        entity.DirectManagerId = newManagerGuid;

        var change = new EmploymentLifecycleChange
        {
            TenantId = entity.TenantId,
            StaffMemberId = entity.Id,
            ChangeType = "ManagerChange",
            EffectiveDate = request.EffectiveDate.Date,
            Reason = request.Reason,
            Notes = request.Notes,
            PreviousDirectManagerId = prevManager,
            NewDirectManagerId = newManagerGuid,
            PreviousSummary = prevManager.HasValue
                ? $"Manager: {prevManagerName ?? "Previous manager"}"
                : "No manager assigned",
            NewSummary = newManagerGuid.HasValue
                ? $"Manager: {newManagerName ?? "Assigned manager"}"
                : "No manager assigned",
        };

        await _lifecycleRepository.AddAsync(change, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
