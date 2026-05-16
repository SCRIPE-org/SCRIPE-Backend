using Compliance.Application.DTOs;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Compliance.Application.Queries.Dsr;

public record GetDsrByIdQuery(Guid DsrId) : IRequest<Result<DsrDetailResponse>>;
