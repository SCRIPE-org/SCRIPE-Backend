using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Domain.Abstractions;
using Hrms.Application.Abstractions;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands;

/// <summary>
/// Handler for UpdateCertificationCommand
/// </summary>
public sealed class UpdateCertificationCommandHandler : IRequestHandler<UpdateCertificationCommand, Result>
{
    private readonly ICertificationRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public UpdateCertificationCommandHandler(
        ICertificationRepository repository,
        IIdEncryptionService idEncryption,
        IHrmsUnitOfWork unitOfWork,
        ILocalizer localizer)
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
    }

    public async Task<Result> Handle(UpdateCertificationCommand request, CancellationToken ct)
    {
        var id = _idEncryption.Decrypt(request.Id);
        if (id == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("certification") }]);
        }

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("certification"));
        }

        entity.StaffMemberId = request.StaffMemberId;
        entity.Name = request.Name;
        entity.Issuer = request.Issuer;
        entity.IssuedOn = request.IssuedOn;
        entity.ExpiresOn = request.ExpiresOn;

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}