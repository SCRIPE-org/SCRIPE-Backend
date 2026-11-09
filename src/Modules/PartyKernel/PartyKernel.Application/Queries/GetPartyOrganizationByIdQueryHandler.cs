using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using PartyKernel.Application.DTOs;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Queries;

/// <summary>
/// Handler for GetPartyOrganizationByIdQuery
/// </summary>
public sealed class GetPartyOrganizationByIdQueryHandler
    : IRequestHandler<GetPartyOrganizationByIdQuery, Result<PartyOrganizationResponse>>
{
    private readonly IPartyOrganizationRepository _repository;
    private readonly IMapper _mapper;
    private readonly ILocalizer _l;
    private readonly IRestrictedFieldsResolver? _restrictedFieldsResolver;

    public GetPartyOrganizationByIdQueryHandler(
        IPartyOrganizationRepository repository,
        IMapper mapper,
        ILocalizer localizer,
        IRestrictedFieldsResolver? restrictedFieldsResolver = null
    )
    {
        _repository = repository;
        _mapper = mapper;
        _l = localizer;
        _restrictedFieldsResolver = restrictedFieldsResolver;
    }

    public async Task<Result<PartyOrganizationResponse>> Handle(
        GetPartyOrganizationByIdQuery request,
        CancellationToken ct
    )
    {
        if (request.Id == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("partyOrganization") }]
            );
        }
        var id = request.Id;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("partyOrganization"));
        }

        var dto = _mapper.Map<PartyOrganizationResponse>(entity);
        if (_restrictedFieldsResolver is not null)
        {
            var restricted = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
                "party-organizations",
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
