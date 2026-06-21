using Compliance.Application.DTOs;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Compliance.Application.Queries.Dsr;

public sealed record GetDsrByIdQuery(Guid DsrId) : IQuery<Result<DsrDetailResponse>>;
