using Compliance.Application.DTOs;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Compliance.Application.Queries.Regulations;

public record GetRegulationsQuery : IRequest<Result<List<RegulationProfileResponse>>>;
