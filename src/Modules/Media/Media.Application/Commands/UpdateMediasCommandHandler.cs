using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Media.Application.Abstractions;
using Media.Application.Services;
using Media.Domain.Interfaces;

namespace Media.Application.Commands;

/// <summary>
/// Handler for UpdateMediasCommand
/// </summary>
public sealed class UpdateMediasCommandHandler : IRequestHandler<UpdateMediasCommand, Result>
{
    private readonly IMediasRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IMediaUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser? _currentUser;

    public UpdateMediasCommandHandler(
        IMediasRepository repository,
        IIdEncryptionService idEncryption,
        IMediaUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser? currentUser = null
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
    }

    public async Task<Result> Handle(UpdateMediasCommand request, CancellationToken ct)
    {
        var decrypted = _idEncryption.TryDecrypt(request.Id);
        if (decrypted is null || decrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("medias") }]
            );
        }
        var id = decrypted.Value;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (
            entity == null
            || entity.IsDeleted
            || !MediasAccessGuard.CanAccessTenant(_currentUser, entity.TenantId)
        )
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("medias"));
        }

        // Check name uniqueness (exclude current entity)
        if (await _repository.NameExistsAsync(request.Name, id, ct))
        {
            return Error.Conflict(ErrorCodes.AlreadyExists, _l.AlreadyExists("medias"));
        }

        entity.Name = request.Name;
        entity.Description = request.Description;
        entity.IsActive = request.IsActive;

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
