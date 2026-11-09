using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Editions.GetEditionById;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Editions.GetEditionById;

/// <summary>Handler for GetEditionByIdQuery.</summary>
/// <summary>
/// Represents the GetEditionByIdQueryHandler type.
/// </summary>
public sealed class GetEditionByIdQueryHandler
    : IRequestHandler<GetEditionByIdQuery, Result<EditionResponse>>
{
    private readonly IEditionRepository _editionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IMapper _mapper;
    private readonly ILocalizer _l;

    public GetEditionByIdQueryHandler(
        IEditionRepository editionRepo,
        IIdEncryptionService idEncryption,
        IMapper mapper,
        ILocalizer localizer
    )
    {
        _editionRepo = editionRepo;
        _idEncryption = idEncryption;
        _mapper = mapper;
        _l = localizer;
    }

    public async Task<Result<EditionResponse>> Handle(
        GetEditionByIdQuery request,
        CancellationToken ct
    )
    {
        var decryptedId = _idEncryption.TryDecrypt(request.Id);
        if (decryptedId is null || decryptedId == Guid.Empty)
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("edition") }]
            );
        var id = decryptedId.Value;

        var edition = await _editionRepo.GetWithFeaturesAsync(id, ct);
        if (edition == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("edition"));

        return _mapper.Map<EditionResponse>(edition);
    }
}
