using Compliance.Application.DTOs;

namespace Compliance.Application.Queries.Regulations;

public record GetRegulationByIdQuery(string Id) : IQuery<RegulationProfileResponse>;
