using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Venue.Application.Authorization;
using Venue.Application.DTOs;
using Venue.Application.Mapping;
using Venue.Domain.Interfaces;

namespace Venue.Application.Queries;

/// <summary>
/// Handler for GetSchedulableResourceByIdQuery.
/// </summary>
public sealed class GetSchedulableResourceByIdQueryHandler
    : IRequestHandler<GetSchedulableResourceByIdQuery, Result<SchedulableResourceResponse>>
{
    private readonly ISchedulableResourceRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly SecureIdMapper _secureIds;
    private readonly ILocalizer _l;
    private readonly VenueOperationalScopeGuard _scope;

    /// <summary>
    /// Initializes a new instance of the <see cref="GetSchedulableResourceByIdQueryHandler"/> class.
    /// </summary>
    public GetSchedulableResourceByIdQueryHandler(
        ISchedulableResourceRepository repository,
        IIdEncryptionService idEncryption,
        SecureIdMapper secureIds,
        ILocalizer localizer,
        VenueOperationalScopeGuard scope
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _secureIds = secureIds;
        _l = localizer;
        _scope = scope;
    }

    /// <summary>
    /// Handles the <see cref="GetSchedulableResourceByIdQuery"/> request.
    /// </summary>
    public async Task<Result<SchedulableResourceResponse>> Handle(
        GetSchedulableResourceByIdQuery request,
        CancellationToken ct
    )
    {
        var decryptedId = _idEncryption.TryDecrypt(request.Id);
        if (decryptedId is null || decryptedId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("schedulableResource") }]
            );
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

        return entity.ToResponse(_secureIds);
    }
}
