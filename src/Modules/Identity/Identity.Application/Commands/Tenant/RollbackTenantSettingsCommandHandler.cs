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
        if (_currentUser.IsImpersonating)
        {
            return Error.Forbidden(
                ErrorCodes.ImpersonationWriteForbidden,
                "Tenant branding settings cannot be rolled back while impersonating another administrator."
            );
        }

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

        if (
            string.Equals(auditEntry.ChangeType, "preset-apply", StringComparison.OrdinalIgnoreCase)
        )
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Dashboard preset application entries cannot be rolled back onto login branding."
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

        var loginValidation = ValidateObjectSnapshotField(
            rollbackTarget.HasLoginBranding,
            rollbackTarget.LoginBrandingJson,
            nameof(rollbackTarget.LoginBrandingJson),
            20000,
            "Stored login branding rollback snapshot failed security sanitization."
        );
        if (loginValidation.IsFailure)
            return loginValidation.Error;

        var authPagesValidation = ValidateObjectSnapshotField(
            rollbackTarget.HasAuthPagesBranding,
            rollbackTarget.AuthPagesBrandingJson,
            nameof(rollbackTarget.AuthPagesBrandingJson),
            15000,
            "Stored auth-pages branding rollback snapshot failed security sanitization."
        );
        if (authPagesValidation.IsFailure)
            return authPagesValidation.Error;

        string? sanitizedDashboardTheme = null;
        if (rollbackTarget.HasDashboardTheme && rollbackTarget.DashboardThemeJson is not null)
        {
            var themeValidation = DashboardThemeJsonValidator.TryValidateStrict(
                rollbackTarget.DashboardThemeJson,
                nameof(rollbackTarget.DashboardThemeJson),
                20000
            );
            if (!themeValidation.IsValid)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    themeValidation.ErrorMessage
                        ?? "Stored dashboard theme rollback snapshot failed security sanitization."
                );
            }

            sanitizedDashboardTheme = themeValidation.SanitizedJson;
        }

        if (rollbackTarget.HasLoginBranding)
        {
            tenant.Settings.LoginBrandingJson = loginValidation.Value;
        }
        if (rollbackTarget.HasAuthPagesBranding)
        {
            tenant.Settings.AuthPagesBrandingJson = authPagesValidation.Value;
        }
        if (rollbackTarget.HasDashboardTheme)
        {
            tenant.Settings.DashboardThemeJson = sanitizedDashboardTheme;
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

        tenant.Settings.AdvanceRowVersion();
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

    private static Result<string?> ValidateObjectSnapshotField(
        bool hasField,
        string? rawJson,
        string fieldName,
        int maxLength,
        string fallbackErrorMessage
    )
    {
        if (!hasField || rawJson is null)
        {
            return Result.Success<string?>(null);
        }

        var normalized = BrandingJsonSanitizer.StripEmptyLegacyCustomCss(rawJson);
        var validationRes = BrandingJsonSanitizer.ValidateAndSanitizeObjectJson(
            normalized,
            fieldName,
            maxLength
        );
        if (!validationRes.IsValid)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                validationRes.ErrorMessage ?? fallbackErrorMessage
            );
        }

        return Result.Success(validationRes.SanitizedJson);
    }
}
