using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using CRM.Application.DTOs.Grants;
using CRM.Domain.Interfaces;

namespace CRM.Application.Queries.Grants;

/// <summary>
/// Lists active (or all) CRM Manager Grants for the ambient tenant.
/// </summary>
public sealed record GetCrmManagerGrantsQuery(bool IncludeInactive = false)
    : IQuery<Result<IReadOnlyList<CrmManagerGrantDto>>>, IRequireFeature
{
    public string RequiredFeatureName => "CRM.ManagerGrants.Enabled";
}

public sealed class GetCrmManagerGrantsQueryHandler
    : IRequestHandler<GetCrmManagerGrantsQuery, Result<IReadOnlyList<CrmManagerGrantDto>>>
{
    private readonly ICrmRecordManagerGrantRepository _grantRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICrmTenantUserLookupReader? _userLookupReader;

    public GetCrmManagerGrantsQueryHandler(
        ICrmRecordManagerGrantRepository grantRepository,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ICrmTenantUserLookupReader? userLookupReader = null
    )
    {
        _grantRepository = grantRepository;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _userLookupReader = userLookupReader;
    }

    public async Task<Result<IReadOnlyList<CrmManagerGrantDto>>> Handle(
        GetCrmManagerGrantsQuery request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
            return Error.Forbidden("CRM_TENANT_CONTEXT_REQUIRED", "A valid tenant context is required.");

        if (!_currentUser.IsSystemProtectedAdmin && !_currentUser.HasPermission("crm.grants.manage"))
            return Error.Forbidden("CRM_FORBIDDEN", "Missing required permission: crm.grants.manage.");

        var grants = await _grantRepository.GetAllForTenantAsync(
            tenantId.Value,
            request.IncludeInactive,
            ct
        );
        var utcNow = DateTime.UtcNow;

        var managerIds = grants.Select(g => g.ManagerUserId).Distinct().ToList();
        var userNames =
            _userLookupReader is not null && managerIds.Count > 0
                ? await _userLookupReader.GetUserDisplayNamesAsync(tenantId.Value, managerIds, ct)
                : new Dictionary<Guid, string>();

        IReadOnlyList<CrmManagerGrantDto> dtos = grants
            .Select(g => new CrmManagerGrantDto(
                Id: _idEncryption.Encrypt(g.Id),
                ManagerUserId: _idEncryption.Encrypt(g.ManagerUserId),
                ManagerDisplayName: userNames.GetValueOrDefault(g.ManagerUserId),
                ScopeKind: g.ScopeKind.ToString(),
                TargetTeamId: g.TargetTeamId.HasValue ? _idEncryption.Encrypt(g.TargetTeamId.Value) : null,
                TargetOwnerUserId: g.TargetOwnerUserId.HasValue
                    ? _idEncryption.Encrypt(g.TargetOwnerUserId.Value)
                    : null,
                TargetEntityType: g.TargetEntityType?.ToString(),
                TargetEntityId: g.TargetEntityId.HasValue
                    ? _idEncryption.Encrypt(g.TargetEntityId.Value)
                    : null,
                GrantedByUserId: _idEncryption.Encrypt(g.GrantedByUserId),
                GrantedAtUtc: g.GrantedAtUtc,
                ExpiresAtUtc: g.ExpiresAtUtc,
                RevokedAtUtc: g.RevokedAtUtc,
                IsActive: g.IsActiveAt(utcNow)
            ))
            .ToList();

        return Result.Success(dtos);
    }
}
