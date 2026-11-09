using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Media.Application.DTOs;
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
    private readonly IMapper _mapper;
    private readonly ILocalizer _l;

    public GetMediasByIdQueryHandler(
        IMediasRepository repository,
        IIdEncryptionService idEncryption,
        IMapper mapper,
        ILocalizer localizer
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _mapper = mapper;
        _l = localizer;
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
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("medias"));
        }

        return _mapper.Map<MediasResponse>(entity);
    }
}
