using Core.Application.Common;
using Core.Application.Messaging;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Menu;

public sealed class GetPageDefinitionsQueryHandler
    : IQueryHandler<GetPageDefinitionsQuery, IReadOnlyList<PageDefinitionResponse>>
{
    private readonly IPageDefinitionRepository _pageDefinitionRepository;

    public GetPageDefinitionsQueryHandler(IPageDefinitionRepository pageDefinitionRepository)
    {
        _pageDefinitionRepository = pageDefinitionRepository;
    }

    public async Task<Result<IReadOnlyList<PageDefinitionResponse>>> Handle(
        GetPageDefinitionsQuery request,
        CancellationToken ct
    )
    {
        var pages = await _pageDefinitionRepository.GetAllActiveAsync(ct);

        var response = pages
            .Select(p => new PageDefinitionResponse(
                p.Id,
                p.Href,
                p.LabelEn,
                p.LabelAr,
                p.Resource,
                p.Icon,
                p.Order
            ))
            .ToList();

        return response.AsReadOnly();
    }
}
