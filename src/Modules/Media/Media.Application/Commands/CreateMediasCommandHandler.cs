using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Domain.Abstractions;
using Media.Application.Abstractions;
using Media.Domain.Interfaces;

namespace Media.Application.Commands;

using Entity = Media.Domain.Entities.Medias;

/// <summary>
/// Handler for CreateMediasCommand
/// </summary>
public sealed class CreateMediasCommandHandler : IRequestHandler<CreateMediasCommand, Result<string>>
{
    private readonly IMediasRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IMediaUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public CreateMediasCommandHandler(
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

    public async Task<Result<string>> Handle(CreateMediasCommand request, CancellationToken ct)
    {
        // Check name uniqueness
        if (await _repository.NameExistsAsync(request.Name, null, ct))
        {
            return Error.Conflict(ErrorCodes.AlreadyExists, _l.AlreadyExists("medias"));
        }

        var entity = new Entity
        {
            Id = Guid.NewGuid(),
            Name = request.Name,
            Description = request.Description,
            IsActive = true,
        };

        await _repository.AddAsync(entity, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(entity.Id);
    }
}