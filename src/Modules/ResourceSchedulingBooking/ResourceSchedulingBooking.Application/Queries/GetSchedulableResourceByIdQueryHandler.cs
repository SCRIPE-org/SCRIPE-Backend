using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using ResourceSchedulingBooking.Application.DTOs;
using ResourceSchedulingBooking.Application.Authorization;
using ResourceSchedulingBooking.Domain.Interfaces;

namespace ResourceSchedulingBooking.Application.Queries;

/// <summary>
/// Handler for GetSchedulableResourceByIdQuery
/// </summary>
public sealed class GetSchedulableResourceByIdQueryHandler
    : IRequestHandler<GetSchedulableResourceByIdQuery, Result<SchedulableResourceResponse>>
{
    private readonly ISchedulableResourceRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IMapper _mapper;
    private readonly ILocalizer _l;
    private readonly VenueOperationalScopeGuard _scope;

    public GetSchedulableResourceByIdQueryHandler(
        ISchedulableResourceRepository repository,
        IIdEncryptionService idEncryption,
        IMapper mapper,
        ILocalizer localizer,
        VenueOperationalScopeGuard scope)
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _mapper = mapper;
        _l = localizer;
        _scope = scope;
    }

    public async Task<Result<SchedulableResourceResponse>> Handle(
        GetSchedulableResourceByIdQuery request,
        CancellationToken ct)
    {
        var decryptedId = _idEncryption.TryDecrypt(request.Id);
        if (decryptedId is null || decryptedId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("schedulableResource") }]);
        }
        var id = decryptedId.Value;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("schedulableResource"));
        }

        var scopeResult = await _scope.EnsureCanAccessAsync(entity, ct);
        if (!scopeResult.IsSuccess)
            return scopeResult.Error;

        return _mapper.Map<SchedulableResourceResponse>(entity);
    }
}
