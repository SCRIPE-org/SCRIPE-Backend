using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Communication.Application.DTOs.Templates;

namespace Communication.Application.Queries.Templates;

public sealed class GetTemplateByIdQueryHandler : IRequestHandler<GetTemplateByIdQuery, Result<MessageTemplateResponse>>
{
    private readonly IMessageTemplateRepository _templateRepository;

    public GetTemplateByIdQueryHandler(IMessageTemplateRepository templateRepository)
    {
        _templateRepository = templateRepository;
    }

    public async Task<Result<MessageTemplateResponse>> Handle(GetTemplateByIdQuery request, CancellationToken ct)
    {
        var template = await _templateRepository.GetByIdAsync(request.Id, ct);

        if (template == null)
        {
            return Result.Failure<MessageTemplateResponse>(Error.NotFound("Template not found."));
        }

        var response = new MessageTemplateResponse(
            template.Id,
            template.Key,
            template.Channel,
            template.Subject,
            template.Body,
            template.Language,
            template.IsActive,
            template.Description,
            template.Category,
            template.Version
        );

        return Result<MessageTemplateResponse>.Success(response);
    }
}
