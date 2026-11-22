using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Queries.Menu;
using Identity.Application.Services;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Clears the current administrator's personal start page override for a single workspace
/// in the server-resolved operating context.
/// </summary>
public sealed class ResetAdminWorkspaceEntryCommandHandler
    : IRequestHandler<ResetAdminWorkspaceEntryCommand, Result>
{
    private readonly ICurrentUser _currentUser;
    private readonly IMenuAccessEvaluationService _menuEvaluationService;
    private readonly IAdminWorkspaceEntryPreferenceRepository _preferenceRepository;
    private readonly IRoleWorkspaceEntryPolicyRepository _rolePolicyRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly INavigationCacheStampService? _navCacheStampService;

    /// <summary>
    /// Initializes a new instance of <see cref="ResetAdminWorkspaceEntryCommandHandler"/>.
    /// </summary>
    public ResetAdminWorkspaceEntryCommandHandler(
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
    /// Validates impersonation, live workspace access, and role enforcement before idempotently
    /// removing the caller's personal workspace entry preference and bumping only their nav stamp.
    /// </summary>
    public async Task<Result> Handle(ResetAdminWorkspaceEntryCommand request, CancellationToken ct)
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
        if (
            targetWorkspace is null
            || !targetWorkspace.IsIncludedInRail
            || targetWorkspace.IsLocked
            || targetWorkspace.AccessibleVisibleItemCount <= 0
        )
        {
            return Error.Validation(
                ErrorCodes.InvalidLandingTarget,
                WorkspaceEntryPolicySecurityHelper.ResolveText(
                    _l,
                    "account.invalidWorkspaceEntryTarget",
                    "The selected workspace start page is invalid or unavailable in your current context."
                )
            );
        }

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
            await WorkspaceEntryPolicySecurityHelper.IsWorkspaceEntryEnforcedForAdminAsync(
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

        var contextKey = WorkspaceEntryPolicySecurityHelper.ResolveContextKey(_currentUser);
        var existing = await _preferenceRepository.GetAsync(
            adminId,
            contextKey,
            targetWorkspace.Workspace.Id,
            ct
        );

        if (existing is null)
            return Result.Success();

        _preferenceRepository.Remove(existing);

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

        return Result.Success();
    }
}
