using Compliance.Application.DTOs;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Compliance.Application.Queries.Dsr;

/// <summary>
/// Query criteria record used to fetch records for get dsr by id query.
/// Contains fields such as DsrId.
/// </summary>
public sealed record GetDsrByIdQuery(Guid DsrId) : IQuery<Result<DsrDetailResponse>>;
