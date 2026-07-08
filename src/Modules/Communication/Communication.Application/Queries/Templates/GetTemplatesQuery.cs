using AstraFlow.Mediator;
using Core.Application.Common;
using Communication.Application.DTOs.Templates;

namespace Communication.Application.Queries.Templates;

public sealed record GetTemplatesQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null
) : IQuery<Result<PagedResult<MessageTemplateListResponse>>>;
