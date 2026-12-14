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
// ROLLBACK SETTINGS to a specific version
// ═══════════════════════════════════════════════════════════

/// <summary>
/// Executes the business operations for processing the <see cref="RollbackTenantSettingsCommand"/>.
/// Integrates with atomic database tracking changes, and localized response codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class RollbackTenantSettingsCommandHandler
    : IRequestHandler<RollbackTenantSettingsCommand, Result>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly ICustomizationRepository _customizationRepo;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of <see cref="RollbackTenantSettingsCommandHandler"/>.
    /// </summary>
    public RollbackTenantSettingsCommandHandler(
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
    /// Rolls back the current tenant's branding configuration to the snapshot before the target version.
    /// </summary>
    public async Task<Result> Handle(RollbackTenantSettingsCommand request, CancellationToken ct)
    {
        var tenantId = _currentUser.TenantId;
        if (!tenantId.HasValue)
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["tenant.systemAdminNoRollback"]
                    ?? "System-level settings do not support rollback. Use the Customizer Studio to make changes."
            );

        var tenant = await _tenantRepository.GetByIdAsync(tenantId.Value, ["Settings"], ct);
        if (tenant?.Settings == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));

        // Find the audit log entry for the target version
        var auditEntry = await _customizationRepo.GetAuditLogByVersionAsync(
            tenantId.Value,
            request.TargetVersion,
            ct
        );

        if (auditEntry == null)
            return Error.NotFound(
                "VERSION_NOT_FOUND",
                _l["tenant.versionNotFound", new { version = request.TargetVersion }]
            );

        var previousBrandingSnapshot = SettingsAuditSnapshotHelper.BuildPublishedBrandingSnapshot(
            scope: "tenant",
            loginBrandingJson: tenant.Settings.LoginBrandingJson,
            authPagesBrandingJson: tenant.Settings.AuthPagesBrandingJson,
            dashboardThemeJson: tenant.Settings.DashboardThemeJson,
            includeAuthPagesField: true,
            includeDashboardThemeField: true
        );
        var rollbackTarget = SettingsAuditSnapshotHelper.ParseForRollback(
            auditEntry.PreviousValueJson
        );
        if (rollbackTarget.HasLoginBranding)
        {
            tenant.Settings.LoginBrandingJson = rollbackTarget.LoginBrandingJson;
        }
        if (rollbackTarget.HasAuthPagesBranding)
        {
            tenant.Settings.AuthPagesBrandingJson = rollbackTarget.AuthPagesBrandingJson;
        }
        if (rollbackTarget.HasDashboardTheme)
        {
            tenant.Settings.DashboardThemeJson = DashboardThemeJsonValidator.ValidateAndSanitize(
                rollbackTarget.DashboardThemeJson,
                out _
            );
        }
        tenant.Settings.DraftBrandingJson = null;
        tenant.Settings.DraftAuthPagesBrandingJson = null;
        tenant.Settings.DraftDashboardThemeJson = null;
        tenant.Settings.SettingsVersion++;

        // Audit log for rollback
        await _customizationRepo.AddAuditLogAsync(
            new SettingsAuditLog
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId.Value,
                ChangedByAdminId = _currentUser.Id!.Value,
                ChangeType = "rollback",
                PreviousValueJson = previousBrandingSnapshot,
                NewValueJson = SettingsAuditSnapshotHelper.BuildPublishedBrandingSnapshot(
                    scope: "tenant",
                    loginBrandingJson: tenant.Settings.LoginBrandingJson,
                    authPagesBrandingJson: tenant.Settings.AuthPagesBrandingJson,
                    dashboardThemeJson: tenant.Settings.DashboardThemeJson,
                    includeAuthPagesField: true,
                    includeDashboardThemeField: true
                ),
                VersionNumber = tenant.Settings.SettingsVersion,
                ChangedAt = DateTime.UtcNow,
            },
            ct
        );

        _tenantRepository.Update(tenant);
        tenant.Settings.AdvanceRowVersion();
        tenant.AdvanceRowVersion();
        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (ex.GetType().Name == "DbUpdateConcurrencyException")
        {
            var conflictMsg = _l["entity.concurrencyConflict"];
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                string.IsNullOrWhiteSpace(conflictMsg)
                || conflictMsg == "entity.concurrencyConflict"
                    ? "The tenant settings were modified by another operation. Please refresh and retry."
                    : conflictMsg
            );
        }

        return Result.Success();
    }
}
