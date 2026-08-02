using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Communication.Application.DTOs.Templates;
using Microsoft.EntityFrameworkCore;

namespace Communication.Application.Queries.Templates;

public sealed class GetTemplatesQueryHandler : IRequestHandler<GetTemplatesQuery, Result<PagedResult<MessageTemplateListResponse>>>
{
    private readonly IMessageTemplateRepository _templateRepository;

    public GetTemplatesQueryHandler(IMessageTemplateRepository templateRepository)
    {
        _templateRepository = templateRepository;
    }

    public async Task<Result<PagedResult<MessageTemplateListResponse>>> Handle(GetTemplatesQuery request, CancellationToken ct)
    {
        var (itemsList, totalCount) = await _templateRepository.GetAllAsync(
            request.Page,
            request.PageSize,
            request.Search,
            null,
            null,
            null,
            null,
            ct
        );

        var list = itemsList.Select(t => new MessageTemplateListResponse(
            t.Id,
            t.Key,
            t.Channel,
            t.Subject,
            t.IsActive,
            t.Category,
            t.Version,
            t.ModifiedAt ?? t.CreatedAt
        )).ToList();

        var pagedResult = new PagedResult<MessageTemplateListResponse>(list, totalCount, request.Page, request.PageSize);
        return Result<PagedResult<MessageTemplateListResponse>>.Success(pagedResult);
    }
}
