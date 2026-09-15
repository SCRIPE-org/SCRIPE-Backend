using Core.Application.Common;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using FacilityOperations.Application.DTOs;
using FacilityOperations.Application.Authorization;
using FacilityOperations.Domain.Interfaces;
using Core.Application.Localization;

namespace FacilityOperations.Application.Queries;

/// <summary>
/// Handler for GetFacilityResourceProfilesQuery
/// </summary>
public sealed class GetFacilityResourceProfilesQueryHandler
    : IRequestHandler<GetFacilityResourceProfilesQuery, Result<PagedResult<FacilityResourceProfileListResponse>>>
{
    private readonly IFacilityResourceProfileRepository _repository;
    private readonly IMapper _mapper;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;
    private readonly FacilityOperationalScopeGuard _scopeGuard;

    public GetFacilityResourceProfilesQueryHandler(
        IFacilityResourceProfileRepository repository,
        IMapper mapper,
        IIdEncryptionService idEncryption,
        ILocalizer localizer,
        FacilityOperationalScopeGuard scopeGuard)
    {
        _repository = repository;
        _mapper = mapper;
        _idEncryption = idEncryption;
        _l = localizer;
        _scopeGuard = scopeGuard;
    }

    public async Task<Result<PagedResult<FacilityResourceProfileListResponse>>> Handle(
        GetFacilityResourceProfilesQuery request,
        CancellationToken ct)
    {
        Guid? facilityId = null;
        if (!string.IsNullOrWhiteSpace(request.FacilityId))
        {
            facilityId = _idEncryption.TryDecrypt(request.FacilityId);
            if (!facilityId.HasValue)
                return Error.Validation(ErrorCodes.InvalidFormat,
                    _l["entity.invalidId", new { entity = _l.Entity("facility") }]);
        }

        var (items, totalCount) = await _repository.GetPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            facilityId,
            ct);

        var authorized = new List<FacilityOperations.Domain.Entities.FacilityResourceProfile>();
        foreach (var item in items)
        {
            if ((await _scopeGuard.EnsureCanAccessAsync(item, ct)).IsSuccess)
                authorized.Add(item);
        }

        var visible = authorized.Count == items.Count ? items : authorized;
        var dtos = _mapper.Map<List<FacilityResourceProfileListResponse>>(visible);
        return new PagedResult<FacilityResourceProfileListResponse>(
            dtos,
            authorized.Count == items.Count ? totalCount : authorized.Count,
            request.Page,
            request.PageSize);
    }
}
