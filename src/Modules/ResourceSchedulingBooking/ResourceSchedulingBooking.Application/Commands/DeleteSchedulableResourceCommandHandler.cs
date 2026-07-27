using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Domain.Abstractions;
using ResourceSchedulingBooking.Application.Abstractions;
using ResourceSchedulingBooking.Domain.Interfaces;

namespace ResourceSchedulingBooking.Application.Commands;

/// <summary>
/// Handler for DeleteSchedulableResourceCommand
/// </summary>
public sealed class DeleteSchedulableResourceCommandHandler : IRequestHandler<DeleteSchedulableResourceCommand, Result>
{
    private readonly ISchedulableResourceRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IResourceSchedulingBookingUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public DeleteSchedulableResourceCommandHandler(
        ISchedulableResourceRepository repository,
        IIdEncryptionService idEncryption,
        IResourceSchedulingBookingUnitOfWork unitOfWork,
        ILocalizer localizer)
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
    }

    public async Task<Result> Handle(DeleteSchedulableResourceCommand request, CancellationToken ct)
    {
        var id = _idEncryption.Decrypt(request.Id);
        if (id == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("schedulableResource") }]);
        }

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("schedulableResource"));
        }

        if (await _repository.HasChildrenAsync(id, ct))
        {
            return Error.Conflict(ErrorCodes.HasDependentChildren, _l["schedulableResource.hasChildren"]);
        }

        _repository.Delete(entity);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}