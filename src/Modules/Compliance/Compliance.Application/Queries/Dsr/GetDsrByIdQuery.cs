using Compliance.Application.DTOs;

namespace Compliance.Application.Queries.Dsr;

public record GetDsrByIdQuery(Guid DsrId) : IQuery<DsrDetailResponse>;
