using AstraFlow.Mediator;
using Core.Application.Common;
using Identity.Application.DTOs.Menu;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Executes read operations to resolve the <see cref="GetActiveMenuOverridesQuery"/> query.
/// Returns empty because runtime menu overrides and backing table are retired (SCRIPE-834).
/// </summary>
public sealed class GetActiveMenuOverridesQueryHandler
    : IRequestHandler<GetActiveMenuOverridesQuery, Result<IReadOnlyList<MenuOverrideDto>>>
{
    /// <summary>
    /// Handles <see cref="GetActiveMenuOverridesQuery"/> and returns an empty list.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>An empty <see cref="Result{T}"/> list.</returns>
    public Task<Result<IReadOnlyList<MenuOverrideDto>>> Handle(
        GetActiveMenuOverridesQuery request,
        CancellationToken ct
    )
    {
        _ = request;
        _ = ct;
        return Task.FromResult(Result.Success<IReadOnlyList<MenuOverrideDto>>([]));
    }
}
