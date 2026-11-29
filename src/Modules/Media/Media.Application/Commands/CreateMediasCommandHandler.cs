using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Media.Application.Abstractions;
using Media.Domain.Interfaces;

namespace Media.Application.Commands;

using Entity = Media.Domain.Entities.Medias;

/// <summary>
/// Handler for CreateMediasCommand
/// </summary>
public sealed class CreateMediasCommandHandler
    : IRequestHandler<CreateMediasCommand, Result<string>>
{
    private readonly IMediasRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IMediaUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public CreateMediasCommandHandler(
        IMediasRepository repository,
        IIdEncryptionService idEncryption,
        IMediaUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILocalizer localizer
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _l = localizer;
    }

    public async Task<Result<string>> Handle(CreateMediasCommand request, CancellationToken ct)
    {
        var tenantId = _currentUser.TenantId;
        if (!tenantId.HasValue)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        // Check name uniqueness. NameExistsAsync runs against the repository's
        // AsNoTracking() query, which the ambient tenant filter already scopes to
        // the caller's own tenant (plus TenantId == null rows) -- so this is a
        // per-tenant uniqueness check, not a global one, purely because Medias now
        // carries a TenantId property (see BaseDbContext.ApplyTenantFilters).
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
            TenantId = tenantId.Value,
        };

        await _repository.AddAsync(entity, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(entity.Id);
    }
}
