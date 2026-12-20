using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.DTOs.Grants;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Commands.Grants;

public sealed class CreateCrmManagerGrantCommandHandler
    : IRequestHandler<CreateCrmManagerGrantCommand, Result<CrmManagerGrantDto>>
{
    private readonly ICrmRecordManagerGrantRepository _grantRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICrmTenantUserLookupReader? _userLookupReader;
    private readonly ICrmTenantTeamLookupReader? _teamLookupReader;

    public CreateCrmManagerGrantCommandHandler(
        ICrmRecordManagerGrantRepository grantRepository,
        ICRMUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ICrmTenantUserLookupReader? userLookupReader = null,
        ICrmTenantTeamLookupReader? teamLookupReader = null
    )
    {
        _grantRepository = grantRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _userLookupReader = userLookupReader;
        _teamLookupReader = teamLookupReader;
    }

    public async Task<Result<CrmManagerGrantDto>> Handle(
        CreateCrmManagerGrantCommand request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        var callerUserId = _currentUser.Id;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
            return Error.Forbidden(
                "CRM_TENANT_CONTEXT_REQUIRED",
                "A valid tenant context is required."
            );
        if (!callerUserId.HasValue || callerUserId.Value == Guid.Empty)
            return Error.Unauthorized(
                "NotAuthenticated",
                "An authenticated user context is required."
            );
        if (
            !_currentUser.IsSystemProtectedAdmin && !_currentUser.HasPermission("crm.grants.manage")
        )
            return Error.Forbidden(
                "CRM_FORBIDDEN",
                "Missing required permission: crm.grants.manage."
            );

        if (
            !CrmViewNarrowingComposer.TryResolveWireGuid(
                request.ManagerUserId,
                _idEncryption,
                out var managerUserId
            )
        )
            return Error.Validation("CRM_INVALID_MANAGER_USER_ID", "Invalid ManagerUserId.");

        if (_userLookupReader is not null)
        {
            var isValid = await _userLookupReader.IsActiveUserInTenantAsync(
                tenantId.Value,
                managerUserId,
                ct
            );
            if (!isValid)
                return Error.Validation(
                    "CRM_INVALID_MANAGER_USER_ID",
                    "Manager user is not active in this tenant."
                );
        }

        if (
            !Enum.TryParse<ManagerGrantScopeKind>(
                request.ScopeKind?.Trim(),
                ignoreCase: true,
                out var scopeKind
            )
        )
            return Error.Validation(
                "CRM_INVALID_GRANT_SCOPE",
                "ScopeKind must be Team, OwnerUser, or Record."
            );

        Guid? targetTeamId = null;
        Guid? targetOwnerUserId = null;
        Guid? targetEntityId = null;
        CrmGrantEntityType? targetEntityType = null;

        if (!string.IsNullOrWhiteSpace(request.TargetEntityType))
        {
            if (
                !Enum.TryParse<CrmGrantEntityType>(
                    request.TargetEntityType.Trim(),
                    ignoreCase: true,
                    out var parsedType
                )
            )
                return Error.Validation("CRM_INVALID_ENTITY_TYPE", "Invalid TargetEntityType.");
            targetEntityType = parsedType;
        }

        switch (scopeKind)
        {
            case ManagerGrantScopeKind.Team:
                if (
                    string.IsNullOrWhiteSpace(request.TargetTeamId)
                    || !CrmViewNarrowingComposer.TryResolveWireGuid(
                        request.TargetTeamId,
                        _idEncryption,
                        out var resolvedTeamId
                    )
                )
                    return Error.Validation(
                        "CRM_TARGET_TEAM_REQUIRED",
                        "TargetTeamId is required for Team grants."
                    );
                if (
                    _teamLookupReader is not null
                    && !await _teamLookupReader.IsActiveTeamInTenantAsync(
                        tenantId.Value,
                        resolvedTeamId,
                        ct
                    )
                )
                    return Error.Validation(
                        "CRM_INVALID_TEAM",
                        "Target team is not active in this tenant."
                    );
                targetTeamId = resolvedTeamId;
                break;

            case ManagerGrantScopeKind.OwnerUser:
                if (
                    string.IsNullOrWhiteSpace(request.TargetOwnerUserId)
                    || !CrmViewNarrowingComposer.TryResolveWireGuid(
                        request.TargetOwnerUserId,
                        _idEncryption,
                        out var resolvedOwnerId
                    )
                )
                    return Error.Validation(
                        "CRM_TARGET_OWNER_REQUIRED",
                        "TargetOwnerUserId is required for OwnerUser grants."
                    );
                if (
                    _userLookupReader is not null
                    && !await _userLookupReader.IsActiveUserInTenantAsync(
                        tenantId.Value,
                        resolvedOwnerId,
                        ct
                    )
                )
                    return Error.Validation(
                        "CRM_INVALID_OWNER_USER",
                        "Target owner user is not active in this tenant."
                    );
                targetOwnerUserId = resolvedOwnerId;
                break;

            case ManagerGrantScopeKind.Record:
                if (
                    !targetEntityType.HasValue
                    || string.IsNullOrWhiteSpace(request.TargetEntityId)
                    || !CrmViewNarrowingComposer.TryResolveWireGuid(
                        request.TargetEntityId,
                        _idEncryption,
                        out var resolvedEntityId
                    )
                )
                    return Error.Validation(
                        "CRM_TARGET_RECORD_REQUIRED",
                        "TargetEntityType and TargetEntityId are required for Record grants."
                    );
                targetEntityId = resolvedEntityId;
                break;
        }

        var utcNow = DateTime.UtcNow;
        var grant = new CrmRecordManagerGrant
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId.Value,
            ManagerUserId = managerUserId,
            ScopeKind = scopeKind,
            TargetTeamId = targetTeamId,
            TargetOwnerUserId = targetOwnerUserId,
            TargetEntityType = targetEntityType,
            TargetEntityId = targetEntityId,
            GrantedByUserId = callerUserId.Value,
            GrantedAtUtc = utcNow,
            ExpiresAtUtc = request.ExpiresAtUtc,
        };

        await _grantRepository.AddAsync(grant, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success(
            new CrmManagerGrantDto(
                Id: _idEncryption.Encrypt(grant.Id),
                ManagerUserId: _idEncryption.Encrypt(grant.ManagerUserId),
                ManagerDisplayName: null,
                ScopeKind: grant.ScopeKind.ToString(),
                TargetTeamId: grant.TargetTeamId.HasValue
                    ? _idEncryption.Encrypt(grant.TargetTeamId.Value)
                    : null,
                TargetOwnerUserId: grant.TargetOwnerUserId.HasValue
                    ? _idEncryption.Encrypt(grant.TargetOwnerUserId.Value)
                    : null,
                TargetEntityType: grant.TargetEntityType?.ToString(),
                TargetEntityId: grant.TargetEntityId.HasValue
                    ? _idEncryption.Encrypt(grant.TargetEntityId.Value)
                    : null,
                GrantedByUserId: _idEncryption.Encrypt(grant.GrantedByUserId),
                GrantedAtUtc: grant.GrantedAtUtc,
                ExpiresAtUtc: grant.ExpiresAtUtc,
                RevokedAtUtc: grant.RevokedAtUtc,
                IsActive: grant.IsActiveAt(utcNow)
            )
        );
    }
}
