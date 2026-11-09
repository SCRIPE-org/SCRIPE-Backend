using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.DTOs.IdentityContext;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.IdentityContext;

/// <summary>
/// Represents the GetScopeGrantsQueryHandler type.
/// </summary>
public sealed class GetScopeGrantsQueryHandler
    : IRequestHandler<GetScopeGrantsQuery, Result<IReadOnlyList<ScopeGrantResponse>>>
{
    private readonly IScopeGrantRepository _scopeGrants;
    private readonly IPermissionRepository _permissions;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;

    public GetScopeGrantsQueryHandler(
        IScopeGrantRepository scopeGrants,
        IPermissionRepository permissions,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption
    )
    {
        _scopeGrants = scopeGrants;
        _permissions = permissions;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
    }

    public async Task<Result<IReadOnlyList<ScopeGrantResponse>>> Handle(
        GetScopeGrantsQuery request,
        CancellationToken ct
    )
    {
        if (!_currentUser.Id.HasValue)
        {
            return Error.Unauthorized();
        }

        var grants = await _scopeGrants.GetActiveForAdminAsync(_currentUser.Id.Value, ct);
        if (grants.Count == 0)
        {
            return Array.Empty<ScopeGrantResponse>();
        }

        var permissionIds = grants.Select(g => g.PermissionId).Distinct().ToList();
        var permissions = (await _permissions.GetByIdsAsync(permissionIds, ct)).ToDictionary(p =>
            p.Id
        );

        return grants
            .Select(g =>
            {
                permissions.TryGetValue(g.PermissionId, out var permission);
                return new ScopeGrantResponse(
                    _idEncryption.Encrypt(g.Id),
                    permission?.Resource ?? string.Empty,
                    permission?.Action ?? string.Empty,
                    g.Scope,
                    g.Reason,
                    g.GrantedAt,
                    g.ExpiresAt,
                    g.IsRevoked
                );
            })
            .ToList();
    }
}
