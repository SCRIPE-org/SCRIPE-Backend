using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Tenant;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Tenant;

// ═══════════════════════════════════════════════════════════
// TOGGLE SAFE MODE (system admin only)
// ═══════════════════════════════════════════════════════════

/// <summary>
/// Executes the business operations for processing the <see cref="ToggleSafeModeCommand"/>.
/// Integrates with atomic database tracking changes, ID parameter decryption checks, and localized response codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class ToggleSafeModeCommandHandler : IRequestHandler<ToggleSafeModeCommand, Result>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly ICustomizationRepository _customizationRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly IRlsElevationScope? _rlsElevation;

    /// <summary>
    /// Initializes a new instance of <see cref="ToggleSafeModeCommandHandler"/>.
    /// </summary>
    public ToggleSafeModeCommandHandler(
        ITenantRepository tenantRepository,
        ICustomizationRepository customizationRepo,
        IIdEncryptionService idEncryption,
        IIdentityUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILocalizer localizer,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _tenantRepository = tenantRepository;
        _customizationRepo = customizationRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _l = localizer;
        _rlsElevation = rlsElevation;
    }

    /// <summary>
    /// Enables or disables customization Safe Mode for a target tenant (platform admins only).
    /// </summary>
    public async Task<Result> Handle(ToggleSafeModeCommand request, CancellationToken ct)
    {
        if (_currentUser.IsImpersonating)
        {
            return Error.Forbidden(
                ErrorCodes.ImpersonationWriteForbidden,
                "Tenant safe mode cannot be modified while impersonating another administrator."
            );
        }

        var tenantIdDecrypted = _idEncryption.TryDecrypt(request.TenantId);
        if (tenantIdDecrypted is null || tenantIdDecrypted == Guid.Empty)
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("tenant") }]
            );
        var tenantId = tenantIdDecrypted.Value;

        // This handler's own header comment states "system admin only." Tenant has no
        // TenantId property so it is never filtered by the ambient tenant filter, and the
        // controller gate is the same ordinary tenants.update permission any tenant admin can
        // hold — without this explicit check any tenants.update holder could force another
        // tenant's Safe Mode on/off. Enforce the stated intent literally: only a caller with
        // no tenant of their own (a genuine platform admin) may act here.
        // See SCRIPE_System_Recovery_Master_Ledger.md NEW-P0-12.
        if (
            _currentUser.TenantId.HasValue
            || !AccountScopePolicyHelper.IsSystemProtectedAdmin(_currentUser)
            || !AccountScopePolicyHelper.HasPermission(_currentUser, "system_settings.update")
        )
            return Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"]);

        using var rlsScope = _rlsElevation?.Begin(
            RlsElevationReason.PlatformCrossTenant,
            "ToggleSafeModeCommandHandler.ToggleSafeMode"
        );

        var tenant = await _tenantRepository.GetByIdWithSettingsAsync(tenantId, ct);
        if (tenant == null || tenant.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));

        var settings = tenant.Settings ?? new TenantSettings { TenantId = tenantId };
        var previousSafeModeSnapshot = SettingsAuditSnapshotHelper.BuildSafeModeSnapshot(
            settings.IsSafeMode
        );
        settings.IsSafeMode = request.Enable;

        // Audit log for safe mode toggle
        await _customizationRepo.AddAuditLogAsync(
            new SettingsAuditLog
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                ChangedByAdminId = _currentUser.Id!.Value,
                ChangeType = request.Enable ? "safe-mode-on" : "safe-mode-off",
                PreviousValueJson = previousSafeModeSnapshot,
                NewValueJson = SettingsAuditSnapshotHelper.BuildSafeModeSnapshot(
                    settings.IsSafeMode
                ),
                VersionNumber = settings.SettingsVersion,
                ChangedAt = DateTime.UtcNow,
            },
            ct
        );

        tenant.Settings = settings;
        settings.AdvanceRowVersion();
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
