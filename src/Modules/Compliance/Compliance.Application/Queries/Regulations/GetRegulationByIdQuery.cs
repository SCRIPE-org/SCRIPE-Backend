using Compliance.Application.DTOs;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Compliance.Application.Queries.Regulations;

public record GetRegulationByIdQuery(string Id) : IRequest<Result<RegulationProfileResponse>>;
