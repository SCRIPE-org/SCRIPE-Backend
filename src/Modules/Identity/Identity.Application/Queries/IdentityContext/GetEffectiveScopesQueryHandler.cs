using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.DTOs.IdentityContext;

namespace Identity.Application.Queries.IdentityContext;

/// <summary>
/// Represents the GetEffectiveScopesQueryHandler type.
/// </summary>
public sealed class GetEffectiveScopesQueryHandler
    : IRequestHandler<GetEffectiveScopesQuery, Result<IReadOnlyList<EffectiveScopeResponse>>>
{
    private readonly IDataScopeService _dataScopeService;
    private readonly ICurrentUser _currentUser;

    /// <summary>
    /// Initializes a new instance of <see cref="GetEffectiveScopesQueryHandler"/>.
    /// </summary>
    /// <param name="dataScopeService">Service for resolving tenant and hierarchical data scoping boundaries.</param>
    /// <param name="currentUser">Accessor for the currently authenticated principal.</param>
    public GetEffectiveScopesQueryHandler(
        IDataScopeService dataScopeService,
        ICurrentUser currentUser
    )
    {
        _dataScopeService = dataScopeService;
        _currentUser = currentUser;
    }

    /// <summary>
    /// Handles <see cref="GetEffectiveScopesQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<IReadOnlyList<EffectiveScopeResponse>>> Handle(
        GetEffectiveScopesQuery request,
        CancellationToken ct
    )
    {
        if (!_currentUser.Id.HasValue)
        {
            return Error.Unauthorized();
        }

        var results = new List<EffectiveScopeResponse>(request.PermissionCodes.Count);
        foreach (var code in request.PermissionCodes)
        {
            var scope = await _dataScopeService.GetEffectiveScopeAsync(code, ct);
            results.Add(new EffectiveScopeResponse(code, scope));
        }

        return results;
    }
}
