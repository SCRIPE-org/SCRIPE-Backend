using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.DTOs.IdentityContext;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.IdentityContext;

/// <summary>
/// Represents the GetTenantMembershipsQueryHandler type.
/// </summary>
public sealed class GetTenantMembershipsQueryHandler
    : IRequestHandler<GetTenantMembershipsQuery, Result<IReadOnlyList<TenantMembershipResponse>>>
{
    private readonly ITenantMembershipRepository _memberships;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;

    /// <summary>
    /// Initializes a new instance of <see cref="GetTenantMembershipsQueryHandler"/>.
    /// </summary>
    /// <param name="memberships">Repository for querying tenant membership records.</param>
    /// <param name="currentUser">Accessor for the currently authenticated principal.</param>
    /// <param name="idEncryption">Service for encrypting and decrypting external entity identifiers.</param>
    public GetTenantMembershipsQueryHandler(
        ITenantMembershipRepository memberships,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption
    )
    {
        _memberships = memberships;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
    }

    /// <summary>
    /// Handles <see cref="GetTenantMembershipsQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<IReadOnlyList<TenantMembershipResponse>>> Handle(
        GetTenantMembershipsQuery request,
        CancellationToken ct
    )
    {
        if (!_currentUser.Id.HasValue)
        {
            return Error.Unauthorized();
        }

        var items = await _memberships.GetActiveForAdminAsync(_currentUser.Id.Value, ct);

        return items
            .Select(m => new TenantMembershipResponse(
                _idEncryption.Encrypt(m.Id),
                _idEncryption.Encrypt(m.MemberTenantId),
                m.EffectiveRoleCode,
                m.GrantedAt,
                m.ExpiresAt
            ))
            .ToList();
    }
}
