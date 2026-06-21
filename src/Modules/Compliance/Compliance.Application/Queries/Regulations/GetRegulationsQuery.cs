using Compliance.Application.DTOs;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Compliance.Application.Queries.Regulations;

public sealed record GetRegulationsQuery : IQuery<Result<List<RegulationProfileResponse>>>;
