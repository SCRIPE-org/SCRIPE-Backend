using Core.Application.Abstractions;
using Core.Application.Abstractions.Sports;
using Core.Application.Common;

namespace SportsCore.Application.Queries;

/// <summary>
/// Query to list canonical sports from the SportsCore Shared Kernel.
/// Gated strictly on <c>SportsCore.Enabled</c>, independent of <c>Academy.Enabled</c>.
/// </summary>
public sealed record GetSportsQuery(bool ActiveOnly = true)
    : IQuery<Result<IReadOnlyList<SportDto>>>,
        IRequireFeature
{
    public string RequiredFeatureName => "SportsCore.Enabled";
}

/// <summary>
/// Query to list disciplines for a given canonical sport.
/// Gated strictly on <c>SportsCore.Enabled</c>, independent of <c>Academy.Enabled</c>.
/// </summary>
public sealed record GetDisciplinesBySportQuery(Guid SportId, bool ActiveOnly = true)
    : IQuery<Result<IReadOnlyList<DisciplineDto>>>,
        IRequireFeature
{
    public string RequiredFeatureName => "SportsCore.Enabled";
}

/// <summary>
/// Query to fetch a single canonical sport by identifier.
/// Gated strictly on <c>SportsCore.Enabled</c>, independent of <c>Academy.Enabled</c>.
/// </summary>
public sealed record GetSportByIdQuery(Guid SportId) : IQuery<Result<SportDto>>, IRequireFeature
{
    public string RequiredFeatureName => "SportsCore.Enabled";
}
