using Compliance.Application.DTOs;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Compliance.Application.Queries.Regulations;

/// <summary>
/// Query to fetch get regulations information.
/// </summary>
public sealed record GetRegulationsQuery : IQuery<Result<List<RegulationProfileResponse>>>;
