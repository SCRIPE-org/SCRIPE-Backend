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
