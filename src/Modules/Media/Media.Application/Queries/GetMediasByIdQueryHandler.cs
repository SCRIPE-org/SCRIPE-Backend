using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Media.Application.DTOs;
using Media.Application.Mapping;
using Media.Application.Services;
using Media.Domain.Interfaces;

namespace Media.Application.Queries;

/// <summary>
/// Handler for GetMediasByIdQuery
/// </summary>
public sealed class GetMediasByIdQueryHandler
    : IRequestHandler<GetMediasByIdQuery, Result<MediasResponse>>
{
    private readonly IMediasRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly SecureIdMapper _ids;
    private readonly ILocalizer _l;
    private readonly ICurrentUser? _currentUser;

    public GetMediasByIdQueryHandler(
        IMediasRepository repository,
        IIdEncryptionService idEncryption,
        SecureIdMapper ids,
        ILocalizer localizer,
        ICurrentUser? currentUser = null
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _ids = ids;
        _l = localizer;
        _currentUser = currentUser;
    }

    public async Task<Result<MediasResponse>> Handle(
        GetMediasByIdQuery request,
        CancellationToken ct
    )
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

        return entity.ToResponse(_ids);
    }
}
