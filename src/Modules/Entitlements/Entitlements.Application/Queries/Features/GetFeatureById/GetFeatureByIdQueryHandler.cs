using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Features.GetFeatureById;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Features.GetFeatureById;

/// <summary>
/// Handler for GetFeatureByIdQuery
/// </summary>
public sealed class GetFeatureByIdQueryHandler
    : IRequestHandler<GetFeatureByIdQuery, Result<FeatureResponse>>
{
    private readonly IFeatureRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IMapper _mapper;
    private readonly ILocalizer _l;

    public GetFeatureByIdQueryHandler(
        IFeatureRepository repository,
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

    public async Task<Result<FeatureResponse>> Handle(
        GetFeatureByIdQuery request,
        CancellationToken ct
    )
    {
        var decryptedId = _idEncryption.TryDecrypt(request.Id);
        if (decryptedId is null || decryptedId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("feature") }]
            );
        }
        var id = decryptedId.Value;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("feature"));
        }

        return _mapper.Map<FeatureResponse>(entity);
    }
}
