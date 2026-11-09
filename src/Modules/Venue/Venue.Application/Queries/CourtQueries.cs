using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Venue.Application.DTOs;

namespace Venue.Application.Queries;

/// <summary>Query for retrieving all active courts.</summary>
public sealed record GetCourtsQuery : IQuery<Result<List<CourtDto>>>;

/// <summary>Query for retrieving a single court by its identifier.</summary>
public sealed record GetCourtByIdQuery(string Id) : IQuery<Result<CourtDto>>;
