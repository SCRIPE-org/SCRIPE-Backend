using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.DTOs;

namespace CustomFields.Application.Policies;

using Entity = CustomFields.Domain.Entities.CustomField;

/// <summary>
/// Enforces the actor/context/legacy compatibility matrix and derives response affordances without
/// treating a null tenant as platform authority.
/// </summary>
public sealed class CustomFieldScopePolicy : ICustomFieldScopePolicy
{
    private const string ManagePermission = "custom-fields.update";

    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _localizer;

    public CustomFieldScopePolicy(ICurrentUser currentUser, ILocalizer localizer)
    {
        _currentUser = currentUser;
        _localizer = localizer;
    }

    public Result<CustomFieldScopeDecision> ResolveCreateScope(
        CustomFieldScope? requestedScope,
        bool? legacyIsGlobal
    )
    {
        if (HasLegacyConflict(requestedScope, legacyIsGlobal))
        {
            return Error.Validation(
                CustomFieldScopeErrorCodes.Conflict,
                _localizer["customFields.scope.conflict"]
            );
        }

        if (!IsAuthenticatedActor)
        {
            return ScopeForbidden();
        }

        if (_currentUser.TenantId is { } tenantId)
        {
            if (
                legacyIsGlobal == true
                || requestedScope is CustomFieldScope.PlatformOnly or CustomFieldScope.Global
            )
            {
                return ScopeForbidden();
            }

            return new CustomFieldScopeDecision(
                CustomFieldScope.Tenant,
                tenantId,
                IsGloballyAvailable: false,
                CanManage: _currentUser.HasPermission(ManagePermission),
                IsInherited: false
            );
        }

        if (!IsTrustedPlatformSuperUser)
        {
            return ScopeForbidden();
        }

        // Compatibility window: legacy true is an explicit Global publication request, but only
        // in trusted platform context. Legacy false/absent cannot choose between the two new
        // platform-owned meanings and therefore fails closed.
        if (requestedScope is null)
        {
            if (legacyIsGlobal == true)
            {
                return PlatformDecision(CustomFieldScope.Global);
            }

            return Error.Validation(
                CustomFieldScopeErrorCodes.Required,
                _localizer["customFields.scope.required"]
            );
        }

        if (requestedScope == CustomFieldScope.Tenant)
        {
            return ScopeForbidden();
        }

        return PlatformDecision(requestedScope.Value);
    }

    public CustomFieldScopeDecision ResolveExistingScope(Entity field)
    {
        var scope = CustomFieldScopeContract.FromSource(field.TenantId, field.IsGloballyAvailable);
        var isInherited =
            IsAuthenticatedActor
            && _currentUser.TenantId.HasValue
            && scope == CustomFieldScope.Global;
        var canManage =
            _currentUser.HasPermission(ManagePermission)
            && scope switch
            {
                CustomFieldScope.Tenant => IsAuthenticatedActor
                    && _currentUser.TenantId.HasValue
                    && _currentUser.TenantId == field.TenantId,
                CustomFieldScope.PlatformOnly or CustomFieldScope.Global =>
                    IsTrustedPlatformSuperUser,
                _ => false,
            };

        return new CustomFieldScopeDecision(
            scope,
            field.TenantId,
            CustomFieldScopeContract.IsGloballyAvailable(scope),
            canManage,
            isInherited
        );
    }

    public Result ValidateUpdateScope(
        Entity field,
        CustomFieldScope? requestedScope,
        bool? legacyIsGlobal
    )
    {
        if (requestedScope is null && legacyIsGlobal is null)
        {
            return Result.Success();
        }

        if (HasLegacyConflict(requestedScope, legacyIsGlobal))
        {
            return Error.Validation(
                CustomFieldScopeErrorCodes.Conflict,
                _localizer["customFields.scope.conflict"]
            );
        }

        var existing = ResolveExistingScope(field);
        if (
            (requestedScope.HasValue && requestedScope.Value != existing.Scope)
            || (legacyIsGlobal.HasValue && legacyIsGlobal.Value != existing.IsGloballyAvailable)
        )
        {
            return Error.Validation(
                CustomFieldScopeErrorCodes.Immutable,
                _localizer["customFields.scope.immutable"]
            );
        }

        return Result.Success();
    }

    private bool IsAuthenticatedActor => _currentUser.IsAuthenticated && _currentUser.Id.HasValue;

    private bool IsTrustedPlatformSuperUser =>
        IsAuthenticatedActor
        && _currentUser.IsOperationalUser
        && _currentUser.IsSuperUser
        && !_currentUser.EffectiveTenantId.HasValue
        && !_currentUser.TenantId.HasValue
        && !_currentUser.ClaimTenantId.HasValue
        && !_currentUser.ContextTenantId.HasValue;

    private static bool HasLegacyConflict(CustomFieldScope? requestedScope, bool? legacyIsGlobal) =>
        requestedScope.HasValue
        && legacyIsGlobal.HasValue
        && legacyIsGlobal.Value
            != CustomFieldScopeContract.IsGloballyAvailable(requestedScope.Value);

    private CustomFieldScopeDecision PlatformDecision(CustomFieldScope scope) =>
        new(
            scope,
            TenantId: null,
            IsGloballyAvailable: CustomFieldScopeContract.IsGloballyAvailable(scope),
            CanManage: _currentUser.HasPermission(ManagePermission),
            IsInherited: false
        );

    private Error ScopeForbidden() =>
        Error.Forbidden(
            CustomFieldScopeErrorCodes.Forbidden,
            _localizer["customFields.scope.forbidden"]
        );
}
