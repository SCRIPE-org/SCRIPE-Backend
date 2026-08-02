using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Domain.Abstractions;
using Hrms.Application.Abstractions;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands;

/// <summary>
/// Handler for UpdateQualificationCommand
/// </summary>
public sealed class UpdateQualificationCommandHandler : IRequestHandler<UpdateQualificationCommand, Result>
{
    private readonly IQualificationRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public UpdateQualificationCommandHandler(
        IQualificationRepository repository,
        IIdEncryptionService idEncryption,
        IHrmsUnitOfWork unitOfWork,
        ILocalizer localizer)
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
    }

    public async Task<Result> Handle(UpdateQualificationCommand request, CancellationToken ct)
    {
        var decrypted = _idEncryption.TryDecrypt(request.Id);
        if (decrypted is null || decrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("qualification") }]);
        }
        var id = decrypted.Value;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("qualification"));
        }

        entity.StaffMemberId = request.StaffMemberId;
        entity.Title = request.Title;
        entity.Institution = request.Institution;
        entity.AwardedOn = request.AwardedOn;

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}