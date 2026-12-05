using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Hrms.Application.Abstractions;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands;

public sealed class DeleteWorkScheduleCommandHandler
    : IRequestHandler<DeleteWorkScheduleCommand, Result>
{
    private readonly IWorkScheduleRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;

    public DeleteWorkScheduleCommandHandler(
        IWorkScheduleRepository repository,
        IIdEncryptionService idEncryption,
        IHrmsUnitOfWork unitOfWork,
        ICurrentUser currentUser
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result> Handle(DeleteWorkScheduleCommand request, CancellationToken ct)
    {
        var tenantId = _currentUser.TenantId;
        if (!tenantId.HasValue)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        var scheduleId = _idEncryption.TryDecrypt(request.Id);
        if (!scheduleId.HasValue || scheduleId.Value == Guid.Empty)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Work schedule not found.");
        }

        var schedule = await _repository.GetByIdAsync(scheduleId.Value, ct);
        if (schedule == null || schedule.TenantId != tenantId.Value)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Work schedule not found.");
        }

        _repository.Delete(schedule);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
