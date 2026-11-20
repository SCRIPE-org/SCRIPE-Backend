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

    /// <summary>
    /// Initializes a new instance of <see cref="GetScopeGrantsQueryHandler"/>.
    /// </summary>
    /// <param name="scopeGrants">Repository for querying explicit permission scope grants.</param>
    /// <param name="permissions">Repository for querying permission definitions.</param>
    /// <param name="currentUser">Accessor for the currently authenticated principal.</param>
    /// <param name="idEncryption">Service for encrypting and decrypting external entity identifiers.</param>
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

    /// <summary>
    /// Handles <see cref="GetScopeGrantsQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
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
