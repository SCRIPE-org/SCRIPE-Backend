using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Domain.Abstractions;
using Media.Application.Abstractions;
using Media.Domain.Interfaces;

namespace Media.Application.Commands;

/// <summary>
/// Handler for DeleteMediasCommand
/// </summary>
public sealed class DeleteMediasCommandHandler : IRequestHandler<DeleteMediasCommand, Result>
{
    private readonly IMediasRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IMediaUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public DeleteMediasCommandHandler(
        IMediasRepository repository,
        IIdEncryptionService idEncryption,
        IMediaUnitOfWork unitOfWork,
        ILocalizer localizer)
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
    }

    public async Task<Result> Handle(DeleteMediasCommand request, CancellationToken ct)
    {
        var id = _idEncryption.Decrypt(request.Id);
        if (id == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("medias") }]);
        }

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("medias"));
        }

        _repository.Delete(entity);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}