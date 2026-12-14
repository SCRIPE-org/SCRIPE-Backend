using System.Text.RegularExpressions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.DashboardPreset;

// ═══════════════════════════════════════════════════════════
// APPLY DASHBOARD PRESET TO CURRENT TENANT
// ═══════════════════════════════════════════════════════════

/// <summary>
/// Executes the business operations for processing the <see cref="ApplyDashboardPresetCommand"/> command.
/// Integrates with atomic database tracking changes, and ID parameter decryption checks, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class ApplyDashboardPresetCommandHandler
    : IRequestHandler<ApplyDashboardPresetCommand, Result>
{
    private readonly ICustomizationRepository _customizationRepo;
    private readonly ITenantRepository _tenantRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of the <see cref="ApplyDashboardPresetCommandHandler"/> class.
    /// </summary>
    public ApplyDashboardPresetCommandHandler(
        ICustomizationRepository customizationRepo,
        ITenantRepository tenantRepository,
        IIdEncryptionService idEncryption,
        IIdentityUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILocalizer localizer
    )
    {
        _customizationRepo = customizationRepo;
        _tenantRepository = tenantRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _l = localizer;
    }

    /// <summary>
    /// Handles the apply dashboard preset operation.
    /// </summary>
    public async Task<Result> Handle(ApplyDashboardPresetCommand request, CancellationToken ct)
    {
        var presetIdDecrypted = _idEncryption.TryDecrypt(request.PresetId);
        if (presetIdDecrypted is null || presetIdDecrypted == Guid.Empty)
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("preset") }]
            );
        var presetId = presetIdDecrypted.Value;

        var preset = await _customizationRepo.GetDashboardPresetByIdAsync(presetId, ct);
        if (preset == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("preset"));

        if (string.IsNullOrEmpty(preset.ThemeDataJson))
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["dashboardPreset.emptyTheme"] ?? "This preset has no theme data to apply."
            );

        var tenantId = _currentUser.EffectiveTenantId ?? _currentUser.TenantId;

        if (tenantId.HasValue)
        {
            if (!_currentUser.HasPermission("tenant_settings.update"))
            {
                return Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"] ?? "Forbidden");
            }

            // Verify the preset is visible to this tenant
            if (!preset.IsSystem && preset.TenantId != tenantId)
                return Error.Forbidden(
                    ErrorCodes.Forbidden,
                    _l["dashboardPreset.notVisible"]
                        ?? "This preset is not available to your tenant."
                );

            var tenant = await _tenantRepository.GetByIdAsync(tenantId.Value, ["Settings"], ct);
            if (tenant?.Settings == null)
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));

            // Copy-on-apply: validate & sanitize preset ThemeDataJson before applying
            if (
                Validation.BrandingJsonSanitizer.ValidateAndApplyThemeJson(
                    preset.ThemeDataJson,
                    nameof(preset.ThemeDataJson),
                    v => tenant.Settings.DashboardThemeJson = v
                ) is
                { } themeErr
            )
            {
                return themeErr;
            }
            tenant.Settings.AdvanceRowVersion();
            _tenantRepository.Update(tenant);
        }
        else
        {
            if (
                _currentUser.ContextTenantId.HasValue
                || !_currentUser.IsSystemProtectedAdmin
                || !_currentUser.HasPermission("system_settings.update")
            )
            {
                return Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"] ?? "Forbidden");
            }

            // System admin — apply to system-level defaults
            var sys =
                await _customizationRepo.GetSystemSettingsAsync(ct)
                ?? new SystemSettings { Id = Guid.NewGuid() };
            if (
                Validation.BrandingJsonSanitizer.ValidateAndApplyThemeJson(
                    preset.ThemeDataJson,
                    nameof(preset.ThemeDataJson),
                    v => sys.DashboardThemeJson = v
                ) is
                { } themeErr
            )
            {
                return themeErr;
            }
            sys.AdvanceRowVersion();
            await _customizationRepo.UpsertSystemSettingsAsync(sys, ct);
        }

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
