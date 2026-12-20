using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Tenant;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Tenant;

// ═══════════════════════════════════════════════════════════
// DISCARD DRAFT
// ═══════════════════════════════════════════════════════════

/// <summary>
/// Executes the business operations for processing the <see cref="DiscardDraftBrandingCommand"/> command.
/// Integrates with atomic database tracking changes, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class DiscardDraftBrandingCommandHandler
    : IRequestHandler<DiscardDraftBrandingCommand, Result>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly ICustomizationRepository _customizationRepo;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of the <see cref="DiscardDraftBrandingCommandHandler"/> class.
    /// </summary>
    public DiscardDraftBrandingCommandHandler(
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
    /// Handles the discard draft branding operation.
    /// </summary>
    public async Task<Result> Handle(DiscardDraftBrandingCommand request, CancellationToken ct)
    {
        if (_currentUser.IsImpersonating)
        {
            return Error.Forbidden(
                ErrorCodes.ImpersonationWriteForbidden,
                "Draft branding cannot be discarded while impersonating another administrator."
            );
        }

        var tenantId = _currentUser.TenantId;

        // ── System Admin → discard system-level draft ──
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

            var sys = await _customizationRepo.GetSystemSettingsAsync(ct);
            if (sys != null)
            {
                var previousSystemDrafts = SettingsAuditSnapshotHelper.BuildDraftBrandingSnapshot(
                    scope: "system",
                    draftBrandingJson: sys.DraftBrandingJson,
                    draftDashboardThemeJson: sys.DraftDashboardThemeJson,
                    includeDashboardThemeField: true
                );
                sys.DraftBrandingJson = null;
                sys.DraftDashboardThemeJson = null;
                await _customizationRepo.UpsertSystemSettingsAsync(sys, ct);
                if (_currentUser.Id is { } adminId && adminId != Guid.Empty)
                {
                    await _customizationRepo.AddAuditLogAsync(
                        new SettingsAuditLog
                        {
                            Id = Guid.NewGuid(),
                            TenantId = null,
                            ChangedByAdminId = adminId,
                            ChangeType = "system_draft-discard",
                            PreviousValueJson = previousSystemDrafts,
                            NewValueJson = SettingsAuditSnapshotHelper.BuildDraftBrandingSnapshot(
                                scope: "system",
                                draftBrandingJson: null,
                                draftDashboardThemeJson: null,
                                includeDashboardThemeField: true
                            ),
                            VersionNumber = sys.SettingsVersion,
                            ChangedAt = DateTime.UtcNow,
                        },
                        ct
                    );
                }
                await _unitOfWork.SaveChangesAsync(ct);
            }
            return Result.Success();
        }

        var tenant = await _tenantRepository.GetByIdAsync(tenantId.Value, ["Settings"], ct);
        if (tenant?.Settings == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));

        // Audit log for discard
        await _customizationRepo.AddAuditLogAsync(
            new SettingsAuditLog
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId.Value,
                ChangedByAdminId = _currentUser.Id!.Value,
                ChangeType = "draft-discard",
                PreviousValueJson = SettingsAuditSnapshotHelper.BuildDraftBrandingSnapshot(
                    scope: "tenant",
                    draftBrandingJson: tenant.Settings.DraftBrandingJson,
                    draftAuthPagesBrandingJson: tenant.Settings.DraftAuthPagesBrandingJson,
                    draftDashboardThemeJson: tenant.Settings.DraftDashboardThemeJson,
                    includeAuthPagesField: true,
                    includeDashboardThemeField: true
                ),
                NewValueJson = SettingsAuditSnapshotHelper.BuildDraftBrandingSnapshot(
                    scope: "tenant",
                    draftBrandingJson: null,
                    draftAuthPagesBrandingJson: null,
                    draftDashboardThemeJson: null,
                    includeAuthPagesField: true,
                    includeDashboardThemeField: true
                ),
                VersionNumber = tenant.Settings.SettingsVersion,
                ChangedAt = DateTime.UtcNow,
            },
            ct
        );

        tenant.Settings.DraftBrandingJson = null;
        tenant.Settings.DraftAuthPagesBrandingJson = null;
        tenant.Settings.DraftDashboardThemeJson = null;

        _tenantRepository.Update(tenant);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
