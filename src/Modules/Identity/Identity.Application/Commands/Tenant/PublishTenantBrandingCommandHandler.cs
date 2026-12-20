using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Tenant;
using Identity.Application.Services;
using Identity.Application.Validation;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Tenant;

// ═══════════════════════════════════════════════════════════
// PUBLISH DRAFT → LIVE (with audit log + optimistic concurrency)
// ═══════════════════════════════════════════════════════════

/// <summary>
/// Publishes draft branding to live with optimistic concurrency.
/// On publish: snapshot current → audit log → apply draft → increment version → clear draft.
/// Returns 409 if ExpectedVersion doesn't match.
/// </summary>
public sealed class PublishTenantBrandingCommandHandler
    : IRequestHandler<PublishTenantBrandingCommand, Result>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly ICustomizationRepository _customizationRepo;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of the <see cref="PublishTenantBrandingCommandHandler"/> class.
    /// </summary>
    public PublishTenantBrandingCommandHandler(
        ITenantRepository tenantRepository,
        ICustomizationRepository customizationRepo,
        IIdentityUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILocalizer localizer
    )
    {
        _tenantRepository = tenantRepository;
        _customizationRepo = customizationRepo;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _l = localizer;
    }

    /// <summary>
    /// Handles the publish tenant branding operation.
    /// </summary>
    public async Task<Result> Handle(PublishTenantBrandingCommand request, CancellationToken ct)
    {
        if (_currentUser.IsImpersonating)
        {
            return Error.Forbidden(
                ErrorCodes.ImpersonationWriteForbidden,
                "Tenant or system branding cannot be published while impersonating another administrator."
            );
        }

        var tenantId = _currentUser.TenantId;

        // ── System Admin → publish system-level branding ──
        if (!tenantId.HasValue)
        {
            if (
                _currentUser.ContextTenantId.HasValue
                || !AccountScopePolicyHelper.IsSystemProtectedAdmin(_currentUser)
                || !AccountScopePolicyHelper.HasPermission(_currentUser, "system_settings.update")
            )
            {
                return AccountScopePolicyHelper.Forbidden(_l);
            }

            return await HandleSystemPublish(request, ct);
        }

        var tenant = await _tenantRepository.GetByIdAsync(tenantId.Value, ["Settings"], ct);
        if (tenant?.Settings == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));

        var settings = tenant.Settings;

        // Optimistic concurrency check
        if (settings.SettingsVersion != request.ExpectedVersion)
        {
            return Error.Conflict(
                "SETTINGS_VERSION_CONFLICT",
                _l[
                    "tenant.settingsVersionConflict",
                    new { expected = request.ExpectedVersion, current = settings.SettingsVersion }
                ]
            );
        }

        if (string.IsNullOrEmpty(settings.DraftBrandingJson))
            return Error.Validation(ErrorCodes.ValidationFailed, _l["tenant.noDraftToPublish"]);

        // Snapshot previous state for audit (before the change)
        var previousBrandingSnapshot = SettingsAuditSnapshotHelper.BuildPublishedBrandingSnapshot(
            scope: "tenant",
            loginBrandingJson: settings.LoginBrandingJson,
            authPagesBrandingJson: settings.AuthPagesBrandingJson,
            dashboardThemeJson: settings.DashboardThemeJson,
            includeAuthPagesField: true,
            includeDashboardThemeField: true
        );

        // Validate & re-sanitize draft branding before promoting draft -> live (F-SEC-002).
        var normalizedDraftBranding = Validation.BrandingJsonSanitizer.StripEmptyLegacyCustomCss(
            settings.DraftBrandingJson
        );
        if (
            Validation.BrandingJsonSanitizer.ValidateAndApplyObjectJson(
                normalizedDraftBranding,
                nameof(settings.DraftBrandingJson),
                20000,
                v => settings.LoginBrandingJson = v
            ) is
            { } draftBrandingErr
        )
            return draftBrandingErr;
        settings.DraftBrandingJson = null;

        // Multi-page branding: draft auth pages → live auth pages
        if (settings.DraftAuthPagesBrandingJson != null)
        {
            if (
                Validation.BrandingJsonSanitizer.ValidateAndApplyObjectJson(
                    settings.DraftAuthPagesBrandingJson,
                    nameof(settings.DraftAuthPagesBrandingJson),
                    15000,
                    v => settings.AuthPagesBrandingJson = v
                ) is
                { } draftAuthErr
            )
                return draftAuthErr;
            settings.DraftAuthPagesBrandingJson = null;
        }
        // Dashboard theme: draft → live (Gap #5 — draft/live separation)
        if (settings.DraftDashboardThemeJson != null)
        {
            if (
                Validation.BrandingJsonSanitizer.ValidateAndApplyThemeJson(
                    settings.DraftDashboardThemeJson,
                    nameof(settings.DraftDashboardThemeJson),
                    v => settings.DashboardThemeJson = v
                ) is
                { } draftThemeErr
            )
                return draftThemeErr;
            settings.DraftDashboardThemeJson = null;
        }
        settings.SettingsVersion++;

        // Write audit log entry (append-only)
        await _customizationRepo.AddAuditLogAsync(
            new SettingsAuditLog
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId.Value,
                ChangedByAdminId = _currentUser.Id!.Value,
                ChangeType = "publish",
                PreviousValueJson = previousBrandingSnapshot,
                NewValueJson = SettingsAuditSnapshotHelper.BuildPublishedBrandingSnapshot(
                    scope: "tenant",
                    loginBrandingJson: settings.LoginBrandingJson,
                    authPagesBrandingJson: settings.AuthPagesBrandingJson,
                    dashboardThemeJson: settings.DashboardThemeJson,
                    includeAuthPagesField: true,
                    includeDashboardThemeField: true
                ),
                VersionNumber = settings.SettingsVersion,
                ChangedAt = DateTime.UtcNow,
            },
            ct
        );

        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }

    /// <summary>
    /// System admin publish: DraftBrandingJson → LoginBrandingJson on SystemSettings.
    /// </summary>
    private async Task<Result> HandleSystemPublish(
        PublishTenantBrandingCommand request,
        CancellationToken ct
    )
    {
        var sys = await _customizationRepo.GetSystemSettingsAsync(ct);
        if (sys == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("systemSettings"));

        // Optimistic concurrency
        if (sys.SettingsVersion != request.ExpectedVersion)
        {
            return Error.Conflict(
                "SETTINGS_VERSION_CONFLICT",
                _l[
                    "tenant.settingsVersionConflict",
                    new { expected = request.ExpectedVersion, current = sys.SettingsVersion }
                ]
            );
        }

        if (string.IsNullOrEmpty(sys.DraftBrandingJson))
            return Error.Validation(ErrorCodes.ValidationFailed, _l["tenant.noDraftToPublish"]);

        // Snapshot previous state for audit
        var previousBrandingSnapshot = SettingsAuditSnapshotHelper.BuildPublishedBrandingSnapshot(
            scope: "system",
            loginBrandingJson: sys.LoginBrandingJson,
            dashboardThemeJson: sys.DashboardThemeJson,
            includeDashboardThemeField: true
        );

        // Publish: draft → live (re-sanitize at publish boundary)
        var normalizedSysDraft = Validation.BrandingJsonSanitizer.StripEmptyLegacyCustomCss(
            sys.DraftBrandingJson
        );
        if (
            Validation.BrandingJsonSanitizer.ValidateAndApplyObjectJson(
                normalizedSysDraft,
                nameof(sys.DraftBrandingJson),
                20000,
                v => sys.LoginBrandingJson = v
            ) is
            { } sysBrandingErr
        )
            return sysBrandingErr;
        sys.DraftBrandingJson = null;
        // Dashboard theme: draft → live (Gap #5)
        if (sys.DraftDashboardThemeJson != null)
        {
            if (
                Validation.BrandingJsonSanitizer.ValidateAndApplyThemeJson(
                    sys.DraftDashboardThemeJson,
                    nameof(sys.DraftDashboardThemeJson),
                    v => sys.DashboardThemeJson = v
                ) is
                { } sysThemeErr
            )
                return sysThemeErr;
            sys.DraftDashboardThemeJson = null;
        }
        sys.SettingsVersion++;

        // Write audit log entry (system-level → TenantId is null)
        await _customizationRepo.AddAuditLogAsync(
            new SettingsAuditLog
            {
                Id = Guid.NewGuid(),
                TenantId = null, // System-level publish — no tenant
                ChangedByAdminId = _currentUser.Id!.Value,
                ChangeType = "system_publish",
                PreviousValueJson = previousBrandingSnapshot,
                NewValueJson = SettingsAuditSnapshotHelper.BuildPublishedBrandingSnapshot(
                    scope: "system",
                    loginBrandingJson: sys.LoginBrandingJson,
                    dashboardThemeJson: sys.DashboardThemeJson,
                    includeDashboardThemeField: true
                ),
                VersionNumber = sys.SettingsVersion,
                ChangedAt = DateTime.UtcNow,
            },
            ct
        );

        await _customizationRepo.UpsertSystemSettingsAsync(sys, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
