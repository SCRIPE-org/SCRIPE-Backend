using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Contacts.Application.DTOs;
using Contacts.Application.Mapping;
using Contacts.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;

namespace Contacts.Application.Queries;

/// <summary>
/// Handler for GetOrganizationProfileByIdQuery
/// </summary>
public sealed class GetOrganizationProfileByIdQueryHandler
    : IRequestHandler<GetOrganizationProfileByIdQuery, Result<OrganizationProfileResponse>>
{
    private readonly IOrganizationProfileRepository _repository;
    private readonly SecureIdMapper _ids;
    private readonly ILocalizer _l;
    private readonly IRestrictedFieldsResolver? _restrictedFieldsResolver;

    public GetOrganizationProfileByIdQueryHandler(
        IOrganizationProfileRepository repository,
        SecureIdMapper ids,
        ILocalizer localizer,
        IRestrictedFieldsResolver? restrictedFieldsResolver = null
    )
    {
        _repository = repository;
        _ids = ids;
        _l = localizer;
        _restrictedFieldsResolver = restrictedFieldsResolver;
    }

    public async Task<Result<OrganizationProfileResponse>> Handle(
        GetOrganizationProfileByIdQuery request,
        CancellationToken ct
    )
    {
        if (request.Id == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("organizationProfile") }]
            );
        }
        var id = request.Id;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("organizationProfile"));
        }

        var dto = entity.ToResponse(_ids);
        if (_restrictedFieldsResolver is not null)
        {
            var restricted = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
                "organization-profiles",
                ct
            );
            if (restricted.Count > 0)
            {
                dto = dto with
                {
                    LegalName = restricted.Contains("LegalName") ? string.Empty : dto.LegalName,
                    TaxId = restricted.Contains("TaxId") ? null : dto.TaxId,
                };
            }
        }

        return dto;
    }
}
