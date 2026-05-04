using Compliance.Application.DTOs;

namespace Compliance.Application.Queries.Regulations;

public record GetRegulationsQuery : IQuery<List<RegulationProfileResponse>>;
