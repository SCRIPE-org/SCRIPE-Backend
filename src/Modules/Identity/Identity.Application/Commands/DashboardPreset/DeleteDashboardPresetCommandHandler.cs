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
// DELETE DASHBOARD PRESET (tenant-owned only)
// ═══════════════════════════════════════════════════════════

/// <summary>
/// Executes the business operations for processing the <see cref="DeleteDashboardPresetCommand"/> command.
/// Integrates with atomic database tracking changes, and ID parameter decryption checks, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class DeleteDashboardPresetCommandHandler
    : IRequestHandler<DeleteDashboardPresetCommand, Result>
{
    private readonly ICustomizationRepository _customizationRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly IFeatureChecker? _featureChecker;

    /// <summary>
    /// Initializes a new instance of the <see cref="DeleteDashboardPresetCommandHandler"/> class.
    /// </summary>
    public DeleteDashboardPresetCommandHandler(
        ICustomizationRepository customizationRepo,
        IIdEncryptionService idEncryption,
        IIdentityUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILocalizer localizer,
        IFeatureChecker? featureChecker = null
    )
    {
        _customizationRepo = customizationRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _l = localizer;
        _featureChecker = featureChecker;
    }

    /// <summary>
    /// Handles the delete dashboard preset operation.
    /// </summary>
    public async Task<Result> Handle(DeleteDashboardPresetCommand request, CancellationToken ct)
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

        // Cannot delete system presets
        if (preset.IsSystem)
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["dashboardPreset.cannotDeleteSystem"] ?? "System presets cannot be deleted."
            );

        // Only the owning tenant (or authorized system admin for system-scoped custom presets) can delete
        var tenantId = _currentUser.EffectiveTenantId ?? _currentUser.TenantId;
        if (tenantId.HasValue)
        {
            if (!_currentUser.HasPermission("tenant_settings.update"))
            {
                return Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"] ?? "Forbidden");
            }

            if (
                _featureChecker != null
                && !await _featureChecker.IsEnabledAsync(
                    tenantId.Value,
                    "Identity.DashboardBuilder.Presets.Enabled",
                    ct
                )
            )
            {
                return Error.Forbidden(
                    ErrorCodes.FeatureDisabled,
                    "Dashboard presets are not enabled for your edition."
                );
            }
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
        }

        if (preset.TenantId != tenantId)
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                _l["dashboardPreset.notOwner"] ?? "You can only delete presets you own."
            );

        _customizationRepo.DeleteDashboardPreset(preset);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
