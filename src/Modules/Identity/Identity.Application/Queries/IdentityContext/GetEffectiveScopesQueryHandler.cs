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

    public GetEffectiveScopesQueryHandler(
        IDataScopeService dataScopeService,
        ICurrentUser currentUser
    )
    {
        _dataScopeService = dataScopeService;
        _currentUser = currentUser;
    }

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
