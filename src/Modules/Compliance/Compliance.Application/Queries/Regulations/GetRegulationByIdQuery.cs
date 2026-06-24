using Compliance.Application.DTOs;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Compliance.Application.Queries.Regulations;

/// <summary>
/// Query to fetch get regulation by id information.
/// </summary>
public sealed record GetRegulationByIdQuery(string Id) : IQuery<Result<RegulationProfileResponse>>;
