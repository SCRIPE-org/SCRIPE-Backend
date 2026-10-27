using AstraFlow.Mediator;
using Core.Application.Common;
using SportsCore.Application.DTOs;

namespace SportsCore.Application.Queries;

public sealed record GetSportsQuery(bool ActiveOnly = true) : IRequest<Result<IReadOnlyList<SportDto>>>;

public sealed record GetDisciplinesBySportQuery(Guid SportId, bool ActiveOnly = true) : IRequest<Result<IReadOnlyList<DisciplineDto>>>;

public sealed record GetSportByIdQuery(Guid SportId) : IRequest<Result<SportDto>>;
