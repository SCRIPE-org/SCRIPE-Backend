using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Hrms.Application.Abstractions;
using Hrms.Application.Services;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands;

public sealed class DeleteWorkScheduleCommandHandler
    : IRequestHandler<DeleteWorkScheduleCommand, Result>
{
    private readonly IWorkScheduleRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public DeleteWorkScheduleCommandHandler(
        IWorkScheduleRepository repository,
        IIdEncryptionService idEncryption,
        IHrmsUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result> Handle(DeleteWorkScheduleCommand request, CancellationToken ct)
    {
        var tenantResult = HrmsBranchScopeHelper.RequireTenantContext(_currentUser);
        if (tenantResult.IsFailure)
        {
            return tenantResult.Error;
        }
        var tenantId = tenantResult.Value;

        var scheduleId = _idEncryption.TryDecrypt(request.Id);
        if (!scheduleId.HasValue || scheduleId.Value == Guid.Empty)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Work schedule not found.");
        }

        var schedule = await _repository.GetByIdAsync(scheduleId.Value, ct);
        if (schedule == null || schedule.TenantId != tenantId)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Work schedule not found.");
        }

        var scopeError = await HrmsBranchScopeHelper.EnsureTenantWideScopeAsync(
            _scopeResolver,
            _currentUser,
            ct,
            tenantId
        );
        if (scopeError is not null)
        {
            return scopeError;
        }

        _repository.Delete(schedule);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
