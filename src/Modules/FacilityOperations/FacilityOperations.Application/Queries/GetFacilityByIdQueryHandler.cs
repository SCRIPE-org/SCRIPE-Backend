using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using FacilityOperations.Application.DTOs;
using FacilityOperations.Domain.Interfaces;

namespace FacilityOperations.Application.Queries;

/// <summary>
/// Handler for GetFacilityByIdQuery
/// </summary>
public sealed class GetFacilityByIdQueryHandler
    : IRequestHandler<GetFacilityByIdQuery, Result<FacilityResponse>>
{
    private readonly IFacilityRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IMapper _mapper;
    private readonly ILocalizer _l;

    public GetFacilityByIdQueryHandler(
        IFacilityRepository repository,
        IIdEncryptionService idEncryption,
        IMapper mapper,
        ILocalizer localizer)
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _mapper = mapper;
        _l = localizer;
    }

    public async Task<Result<FacilityResponse>> Handle(
        GetFacilityByIdQuery request,
        CancellationToken ct)
    {
        var decryptedId = _idEncryption.TryDecrypt(request.Id);
        if (decryptedId is null || decryptedId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("facility") }]);
        }
        var id = decryptedId.Value;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("facility"));
        }

        return _mapper.Map<FacilityResponse>(entity);
    }
}
