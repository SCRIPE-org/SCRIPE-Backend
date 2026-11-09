using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.DTOs.IdentityContext;

namespace Identity.Application.Queries.IdentityContext;

/// <summary>
/// Represents the GetActorContextQueryHandler type.
/// </summary>
public sealed class GetActorContextQueryHandler
    : IRequestHandler<GetActorContextQuery, Result<ActorContextResponse>>
{
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;

    public GetActorContextQueryHandler(ICurrentUser currentUser, IIdEncryptionService idEncryption)
    {
        _currentUser = currentUser;
        _idEncryption = idEncryption;
    }

    public Task<Result<ActorContextResponse>> Handle(
        GetActorContextQuery request,
        CancellationToken ct
    )
    {
        if (!_currentUser.Id.HasValue)
        {
            return Task.FromResult<Result<ActorContextResponse>>(Error.Unauthorized());
        }

        var response = new ActorContextResponse(
            AdminId: _idEncryption.Encrypt(_currentUser.Id.Value),
            HomeTenantId: _currentUser.ClaimTenantId.HasValue
                ? _idEncryption.Encrypt(_currentUser.ClaimTenantId.Value)
                : null,
            EffectiveTenantId: _currentUser.EffectiveTenantId.HasValue
                ? _idEncryption.Encrypt(_currentUser.EffectiveTenantId.Value)
                : null,
            IsSystemProtectedAdmin: _currentUser.IsSystemProtectedAdmin,
            IsSuperAdmin: _currentUser.IsSuperAdmin,
            TenantHierarchyPath: _currentUser.TenantHierarchyPath
        );

        return Task.FromResult<Result<ActorContextResponse>>(response);
    }
}
