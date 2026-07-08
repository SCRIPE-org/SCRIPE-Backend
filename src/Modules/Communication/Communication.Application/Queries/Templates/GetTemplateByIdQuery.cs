using AstraFlow.Mediator;
using Core.Application.Common;
using Communication.Application.DTOs.Templates;

namespace Communication.Application.Queries.Templates;

public sealed record GetTemplateByIdQuery(Guid Id) : IQuery<Result<MessageTemplateResponse>>;
