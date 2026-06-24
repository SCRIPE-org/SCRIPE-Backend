using Compliance.Application.DTOs;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Compliance.Application.Queries.Dsr;

/// <summary>
/// Query to fetch get dsr by id information.
/// </summary>
public sealed record GetDsrByIdQuery(Guid DsrId) : IQuery<Result<DsrDetailResponse>>;
