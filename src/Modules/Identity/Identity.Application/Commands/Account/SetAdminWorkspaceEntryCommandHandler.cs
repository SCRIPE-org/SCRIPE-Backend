using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Account;
using Identity.Application.Queries.Menu;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Saves or updates the current administrator's personal start page override for a single workspace
/// in the server-resolved operating context.
/// </summary>
public sealed class SetAdminWorkspaceEntryCommandHandler
    : IRequestHandler<SetAdminWorkspaceEntryCommand, Result<AdminWorkspaceEntryPreferenceDto>>
{
    private readonly ICurrentUser _currentUser;
    private readonly IMenuAccessEvaluationService _menuEvaluationService;
    private readonly IAdminWorkspaceEntryPreferenceRepository _preferenceRepository;
    private readonly IRoleWorkspaceEntryPolicyRepository _rolePolicyRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly INavigationCacheStampService? _navCacheStampService;

    /// <summary>
    /// Initializes a new instance of <see cref="SetAdminWorkspaceEntryCommandHandler"/>.
    /// </summary>
    public SetAdminWorkspaceEntryCommandHandler(
        ICurrentUser currentUser,
        IMenuAccessEvaluationService menuEvaluationService,
        IAdminWorkspaceEntryPreferenceRepository preferenceRepository,
        IRoleWorkspaceEntryPolicyRepository rolePolicyRepository,
        IIdentityUnitOfWork unitOfWork,
        ILocalizer localizer,
        INavigationCacheStampService? navCacheStampService = null
    )
    {
        _currentUser = currentUser;
        _menuEvaluationService = menuEvaluationService;
        _preferenceRepository = preferenceRepository;
        _rolePolicyRepository = rolePolicyRepository;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _navCacheStampService = navCacheStampService;
    }

    /// <summary>
    /// Validates live workspace &amp; menu authorization, rejects role-enforced overrides for non-SuperAdmins,
    /// persists or reactivates the preference, and bumps only the caller's personal navigation cache stamp.
    /// </summary>
    public async Task<Result<AdminWorkspaceEntryPreferenceDto>> Handle(
        SetAdminWorkspaceEntryCommand request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is not Guid adminId)
            return Error.Unauthorized(ErrorCodes.Unauthorized, _l["auth.notAuthenticated"]);

        if (_currentUser.IsImpersonating)
        {
            return Error.Forbidden(
                ErrorCodes.ImpersonationWriteForbidden,
                WorkspaceEntryPolicySecurityHelper.ResolveText(
                    _l,
                    "auth.impersonationWriteForbidden",
                    "Account preferences cannot be modified while impersonating another admin."
                )
            );
        }

        var evaluation = await _menuEvaluationService.EvaluateForCurrentUserAsync(ct);

        var targetWorkspace = evaluation.Workspaces.FirstOrDefault(w =>
            string.Equals(
                w.Workspace.Key,
                request.WorkspaceKey.Trim(),
                StringComparison.OrdinalIgnoreCase
            )
        );

        var effectiveTenantId = WorkspaceEntryPolicySecurityHelper.ResolveEffectiveTenantId(
            _currentUser
        );
        var isSuperAdminImmune = WorkspaceEntryPolicySecurityHelper.IsSuperAdminImmuneInContext(
            _currentUser.IsSystemProtectedAdmin,
            _currentUser.IsSuperAdmin,
            _currentUser.ClaimTenantId,
            _currentUser.IsMembershipContext,
            effectiveTenantId,
            evaluation.ScopedRoles
        );

        if (
            targetWorkspace is not null
            && targetWorkspace.IsIncludedInRail
            && !targetWorkspace.IsLocked
            && await WorkspaceEntryPolicySecurityHelper.IsWorkspaceEntryEnforcedForAdminAsync(
                targetWorkspace.Workspace.Id,
                evaluation,
                isSuperAdminImmune,
                _rolePolicyRepository,
                ct
            )
        )
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                WorkspaceEntryPolicySecurityHelper.ResolveText(
                    _l,
                    "account.workspaceEntryEnforcedByRole",
                    "This workspace's start page is enforced by an assigned role and cannot be overridden personally."
                )
            );
        }

        var validation = LandingTargetValidator.ValidateWorkspaceEntryForAdmin(
            request.WorkspaceKey,
            request.Payload.Target,
            evaluation,
            _l
        );
        if (validation.IsFailure)
            return validation.Error;

        var (validatedWorkspace, validatedItem, normalizedTarget) = validation.Value;
        var contextKey = WorkspaceEntryPolicySecurityHelper.ResolveContextKey(_currentUser);
        var expectedRowVersion = request.Payload.RowVersion ?? request.RowVersion;

        var existing = await _preferenceRepository.GetIncludingDeletedAsync(
            adminId,
            contextKey,
            validatedWorkspace.Workspace.Id,
            ct
        );

        if (
            existing is { IsDeleted: false }
            && expectedRowVersion is { Length: > 0 }
            && !AccountConcurrencyHelper.MatchesVersion(existing.RowVersion, expectedRowVersion)
        )
        {
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                "CONFLICT: Your workspace start-page preference was modified by another session. Please refresh and retry."
            );
        }

        if (existing is null)
        {
            existing = AdminWorkspaceEntryPreference.Create(
                adminId,
                contextKey,
                validatedWorkspace.Workspace.Id,
                validatedItem.Item.Id
            );
            await _preferenceRepository.AddAsync(existing, ct);
        }
        else if (existing.IsDeleted)
        {
            existing.Reactivate(validatedItem.Item.Id);
        }
        else if (existing.MenuItemId != validatedItem.Item.Id)
        {
            existing.UpdateMenuItem(validatedItem.Item.Id);
        }

        var commitError = await AccountConcurrencyHelper.SaveChangesOrConflictAsync(
            _unitOfWork,
            "Your workspace start-page preference was modified by another operation. Please refresh and retry.",
            ct
        );
        if (commitError is not null)
            return commitError;

        await WorkspaceEntryPolicySecurityHelper.BumpPersonalNavigationCacheAsync(
            _navCacheStampService,
            adminId,
            ct
        );

        var updatedAt = existing.ModifiedAt ?? existing.CreatedAt;
        if (updatedAt == default)
            updatedAt = DateTime.UtcNow;

        return new AdminWorkspaceEntryPreferenceDto(
            WorkspaceKey: validatedWorkspace.Workspace.Key,
            ContextKey: existing.ContextKey,
            Target: normalizedTarget,
            MenuItemSlug: validatedItem.Item.Slug,
            MenuItemNameEn: validatedItem.Item.NameEn,
            MenuItemNameAr: validatedItem.Item.NameAr,
            Route: validatedItem.NormalizedRoute ?? validatedItem.Item.Href ?? string.Empty,
            UpdatedAt: updatedAt
        );
    }
}
