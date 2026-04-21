using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Tenant;


// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// PUBLISH DRAFT â†’ LIVE (with audit log + optimistic concurrency)
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>
/// Publishes draft branding to live with optimistic concurrency.
/// On publish: snapshot current â†’ audit log â†’ apply draft â†’ increment version â†’ clear draft.
/// Returns 409 if ExpectedVersion doesn't match.
/// </summary>
public sealed class PublishTenantBrandingCommandHandler
    : ICommandHandler<PublishTenantBrandingCommand>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly ICustomizationRepository _customizationRepo;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public PublishTenantBrandingCommandHandler(
        ITenantRepository tenantRepository,
        ICustomizationRepository customizationRepo,
        IIdentityUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILocalizer localizer)
    {
        _tenantRepository = tenantRepository;
        _customizationRepo = customizationRepo;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _l = localizer;
    }

    public async Task<Result> Handle(PublishTenantBrandingCommand request, CancellationToken ct)
    {
        var tenantId = _currentUser.TenantId;

        // â”€â”€ System Admin â†’ publish system-level branding â”€â”€
        if (!tenantId.HasValue)
            return await HandleSystemPublish(request, ct);

        var tenant = await _tenantRepository.GetByIdAsync(tenantId.Value, ["Settings"], ct);
        if (tenant?.Settings == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));

        var settings = tenant.Settings;

        // Optimistic concurrency check
        if (settings.SettingsVersion != request.ExpectedVersion)
        {
            return Error.Conflict(
                "SETTINGS_VERSION_CONFLICT",
                _l["tenant.settingsVersionConflict", new { expected = request.ExpectedVersion, current = settings.SettingsVersion }]);
        }

        if (string.IsNullOrEmpty(settings.DraftBrandingJson))
            return Error.Validation(ErrorCodes.ValidationFailed, _l["tenant.noDraftToPublish"]);

        // Snapshot previous state for audit (before the change)
        var previousBranding = settings.LoginBrandingJson;

        // Publish: draft â†’ live
        settings.LoginBrandingJson = settings.DraftBrandingJson;
        settings.DraftBrandingJson = null;
        // Multi-page branding: draft auth pages â†’ live auth pages
        if (settings.DraftAuthPagesBrandingJson != null)
        {
            settings.AuthPagesBrandingJson = settings.DraftAuthPagesBrandingJson;
            settings.DraftAuthPagesBrandingJson = null;
        }
        // Dashboard theme: draft â†’ live (Gap #5 â€” draft/live separation)
        if (settings.DraftDashboardThemeJson != null)
        {
            settings.DashboardThemeJson = settings.DraftDashboardThemeJson;
            settings.DraftDashboardThemeJson = null;
        }
        settings.SettingsVersion++;

        // Write audit log entry (append-only)
        await _customizationRepo.AddAuditLogAsync(new SettingsAuditLog
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId.Value,
            ChangedByAdminId = _currentUser.Id!.Value,
            ChangeType = "publish",
            PreviousValueJson = previousBranding,
            NewValueJson = settings.LoginBrandingJson,
            VersionNumber = settings.SettingsVersion,
            ChangedAt = DateTime.UtcNow
        }, ct);

        _tenantRepository.Update(tenant);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }

    /// <summary>
    /// System admin publish: DraftBrandingJson â†’ LoginBrandingJson on SystemSettings.
    /// </summary>
    private async Task<Result> HandleSystemPublish(PublishTenantBrandingCommand request, CancellationToken ct)
    {
        var sys = await _customizationRepo.GetSystemSettingsAsync(ct);
        if (sys == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("systemSettings"));

        // Optimistic concurrency
        if (sys.SettingsVersion != request.ExpectedVersion)
        {
            return Error.Conflict(
                "SETTINGS_VERSION_CONFLICT",
                _l["tenant.settingsVersionConflict", new { expected = request.ExpectedVersion, current = sys.SettingsVersion }]);
        }

        if (string.IsNullOrEmpty(sys.DraftBrandingJson))
            return Error.Validation(ErrorCodes.ValidationFailed, _l["tenant.noDraftToPublish"]);

        // Snapshot previous state for audit
        var previousBranding = sys.LoginBrandingJson;

        // Publish: draft â†’ live
        sys.LoginBrandingJson = sys.DraftBrandingJson;
        sys.DraftBrandingJson = null;
        // Dashboard theme: draft â†’ live (Gap #5)
        if (sys.DraftDashboardThemeJson != null)
        {
            sys.DashboardThemeJson = sys.DraftDashboardThemeJson;
            sys.DraftDashboardThemeJson = null;
        }
        sys.SettingsVersion++;

        // Write audit log entry (system-level â†’ TenantId is null)
        await _customizationRepo.AddAuditLogAsync(new SettingsAuditLog
        {
            Id = Guid.NewGuid(),
            TenantId = null, // System-level publish â€” no tenant
            ChangedByAdminId = _currentUser.Id!.Value,
            ChangeType = "system_publish",
            PreviousValueJson = previousBranding,
            NewValueJson = sys.LoginBrandingJson,
            VersionNumber = sys.SettingsVersion,
            ChangedAt = DateTime.UtcNow
        }, ct);

        await _customizationRepo.UpsertSystemSettingsAsync(sys, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
