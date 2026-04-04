using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Tenant;

// ═══════════════════════════════════════════════════════════
// PUBLISH DRAFT → LIVE (with audit log + optimistic concurrency)
// ═══════════════════════════════════════════════════════════

/// <summary>
/// Publishes draft branding to live with optimistic concurrency.
/// On publish: snapshot current → audit log → apply draft → increment version → clear draft.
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

        // ── System Admin → publish system-level branding ──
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

        // Publish: draft → live
        settings.LoginBrandingJson = settings.DraftBrandingJson;
        settings.DraftBrandingJson = null;
        // Multi-page branding: draft auth pages → live auth pages
        if (settings.DraftAuthPagesBrandingJson != null)
        {
            settings.AuthPagesBrandingJson = settings.DraftAuthPagesBrandingJson;
            settings.DraftAuthPagesBrandingJson = null;
        }
        // Dashboard theme: draft → live (Gap #5 — draft/live separation)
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
    /// System admin publish: DraftBrandingJson → LoginBrandingJson on SystemSettings.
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

        // Publish: draft → live
        sys.LoginBrandingJson = sys.DraftBrandingJson;
        sys.DraftBrandingJson = null;
        // Dashboard theme: draft → live (Gap #5)
        if (sys.DraftDashboardThemeJson != null)
        {
            sys.DashboardThemeJson = sys.DraftDashboardThemeJson;
            sys.DraftDashboardThemeJson = null;
        }
        sys.SettingsVersion++;

        // Write audit log entry (system-level → TenantId is null)
        await _customizationRepo.AddAuditLogAsync(new SettingsAuditLog
        {
            Id = Guid.NewGuid(),
            TenantId = null, // System-level publish — no tenant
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

// ═══════════════════════════════════════════════════════════
// DISCARD DRAFT
// ═══════════════════════════════════════════════════════════

public sealed class DiscardDraftBrandingCommandHandler
    : ICommandHandler<DiscardDraftBrandingCommand>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly ICustomizationRepository _customizationRepo;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public DiscardDraftBrandingCommandHandler(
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

    public async Task<Result> Handle(DiscardDraftBrandingCommand request, CancellationToken ct)
    {
        var tenantId = _currentUser.TenantId;

        // ── System Admin → discard system-level draft ──
        if (!tenantId.HasValue)
        {
            var sys = await _customizationRepo.GetSystemSettingsAsync(ct);
            if (sys != null)
            {
                sys.DraftBrandingJson = null;
                await _customizationRepo.UpsertSystemSettingsAsync(sys, ct);
                await _unitOfWork.SaveChangesAsync(ct);
            }
            return Result.Success();
        }

        var tenant = await _tenantRepository.GetByIdAsync(tenantId.Value, ["Settings"], ct);
        if (tenant?.Settings == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));

        // Audit log for discard
        await _customizationRepo.AddAuditLogAsync(new SettingsAuditLog
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId.Value,
            ChangedByAdminId = _currentUser.Id!.Value,
            ChangeType = "draft-discard",
            PreviousValueJson = tenant.Settings.DraftBrandingJson,
            NewValueJson = null,
            VersionNumber = tenant.Settings.SettingsVersion,
            ChangedAt = DateTime.UtcNow
        }, ct);

        tenant.Settings.DraftBrandingJson = null;
        tenant.Settings.DraftAuthPagesBrandingJson = null;
        tenant.Settings.DraftDashboardThemeJson = null;

        _tenantRepository.Update(tenant);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}

// ═══════════════════════════════════════════════════════════
// TOGGLE SAFE MODE (system admin only)
// ═══════════════════════════════════════════════════════════

public sealed class ToggleSafeModeCommandHandler
    : ICommandHandler<ToggleSafeModeCommand>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly ICustomizationRepository _customizationRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public ToggleSafeModeCommandHandler(
        ITenantRepository tenantRepository,
        ICustomizationRepository customizationRepo,
        IIdEncryptionService idEncryption,
        IIdentityUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILocalizer localizer)
    {
        _tenantRepository = tenantRepository;
        _customizationRepo = customizationRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _l = localizer;
    }

    public async Task<Result> Handle(ToggleSafeModeCommand request, CancellationToken ct)
    {
        var tenantId = _idEncryption.Decrypt(request.TenantId);
        if (tenantId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, _l["entity.invalidId", new { entity = _l.Entity("tenant") }]);

        var tenant = await _tenantRepository.GetByIdAsync(tenantId, ["Settings"], ct);
        if (tenant == null || tenant.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));

        var settings = tenant.Settings ?? new TenantSettings { TenantId = tenantId };
        settings.IsSafeMode = request.Enable;

        // Audit log for safe mode toggle
        await _customizationRepo.AddAuditLogAsync(new SettingsAuditLog
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ChangedByAdminId = _currentUser.Id!.Value,
            ChangeType = request.Enable ? "safe-mode-on" : "safe-mode-off",
            PreviousValueJson = null,
            NewValueJson = null,
            VersionNumber = settings.SettingsVersion,
            ChangedAt = DateTime.UtcNow
        }, ct);

        tenant.Settings = settings;
        _tenantRepository.Update(tenant);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}

// ═══════════════════════════════════════════════════════════
// ROLLBACK SETTINGS to a specific version
// ═══════════════════════════════════════════════════════════

public sealed class RollbackTenantSettingsCommandHandler
    : ICommandHandler<RollbackTenantSettingsCommand>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly ICustomizationRepository _customizationRepo;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public RollbackTenantSettingsCommandHandler(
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

    public async Task<Result> Handle(RollbackTenantSettingsCommand request, CancellationToken ct)
    {
        var tenantId = _currentUser.TenantId;
        if (!tenantId.HasValue)
            return Error.Validation(ErrorCodes.ValidationFailed,
                _l["tenant.systemAdminNoRollback"] ?? "System-level settings do not support rollback. Use the Customizer Studio to make changes.");

        var tenant = await _tenantRepository.GetByIdAsync(tenantId.Value, ["Settings"], ct);
        if (tenant?.Settings == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));

        // Find the audit log entry for the target version
        var auditEntry = await _customizationRepo.GetAuditLogByVersionAsync(
            tenantId.Value, request.TargetVersion, ct);

        if (auditEntry == null)
            return Error.NotFound("VERSION_NOT_FOUND",
                _l["tenant.versionNotFound", new { version = request.TargetVersion }]);

        // We rollback the LoginBrandingJson to what it was BEFORE the target version change
        // (i.e., restore PreviousValueJson from that snapshot)
        var previousBranding = tenant.Settings.LoginBrandingJson;
        tenant.Settings.LoginBrandingJson = auditEntry.PreviousValueJson;
        tenant.Settings.DraftBrandingJson = null;
        tenant.Settings.SettingsVersion++;

        // Audit log for rollback
        await _customizationRepo.AddAuditLogAsync(new SettingsAuditLog
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId.Value,
            ChangedByAdminId = _currentUser.Id!.Value,
            ChangeType = "rollback",
            PreviousValueJson = previousBranding,
            NewValueJson = tenant.Settings.LoginBrandingJson,
            VersionNumber = tenant.Settings.SettingsVersion,
            ChangedAt = DateTime.UtcNow
        }, ct);

        _tenantRepository.Update(tenant);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}

// ═══════════════════════════════════════════════════════════
// GET SETTINGS AUDIT LOG (version history)
// ═══════════════════════════════════════════════════════════

public sealed class GetSettingsAuditLogQueryHandler
    : IQueryHandler<GetSettingsAuditLogQuery, PagedResult<SettingsAuditLogEntry>>
{
    private readonly ICustomizationRepository _customizationRepo;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public GetSettingsAuditLogQueryHandler(
        ICustomizationRepository customizationRepo,
        ICurrentUser currentUser,
        ILocalizer localizer)
    {
        _customizationRepo = customizationRepo;
        _currentUser = currentUser;
        _l = localizer;
    }

    public async Task<Result<PagedResult<SettingsAuditLogEntry>>> Handle(
        GetSettingsAuditLogQuery request, CancellationToken ct)
    {
        var tenantId = _currentUser.TenantId; // null for system admin

        var (items, totalCount) = await _customizationRepo.GetAuditLogPagedAsync(
            tenantId, request.Page, request.PageSize, ct);

        var entries = items.Select(x => new SettingsAuditLogEntry
        {
            VersionNumber = x.VersionNumber,
            ChangeType = x.ChangeType,
            ChangedByAdminName = x.ChangedByAdmin?.Username,
            ChangedAt = x.ChangedAt,
        }).ToList();

        return new PagedResult<SettingsAuditLogEntry>(entries, totalCount, request.Page, request.PageSize);
    }
}

// ═══════════════════════════════════════════════════════════
// SYSTEM SETTINGS (GET / UPDATE) — platform defaults
// ═══════════════════════════════════════════════════════════

public sealed class GetSystemSettingsQueryHandler
    : IQueryHandler<GetSystemSettingsQuery, SystemSettingsResponse>
{
    private readonly ICustomizationRepository _customizationRepo;

    public GetSystemSettingsQueryHandler(ICustomizationRepository customizationRepo)
    {
        _customizationRepo = customizationRepo;
    }

    public async Task<Result<SystemSettingsResponse>> Handle(
        GetSystemSettingsQuery request, CancellationToken ct)
    {
        var settings = await _customizationRepo.GetSystemSettingsAsync(ct);
        return new SystemSettingsResponse
        {
            DefaultThemeJson = settings?.DefaultThemeJson,
            LayoutCatalogJson = settings?.LayoutCatalogJson,
            SlotRegistryJson = settings?.SlotRegistryJson,
            // Login branding defaults
            LoginBrandingJson = settings?.LoginBrandingJson,
            SlotConfigJson = settings?.SlotConfigJson,
            DraftBrandingJson = settings?.DraftBrandingJson,
            DefaultCompanyName = settings?.DefaultCompanyName,
            DefaultLogoUrl = settings?.DefaultLogoUrl,
            DefaultFaviconUrl = settings?.DefaultFaviconUrl,
            DefaultLoginHeadline = settings?.DefaultLoginHeadline,
            DefaultLoginSubtitle = settings?.DefaultLoginSubtitle,
            DefaultPrimaryColor = settings?.DefaultPrimaryColor,
            DefaultSecondaryColor = settings?.DefaultSecondaryColor,
            DefaultTermsOfServiceUrl = settings?.DefaultTermsOfServiceUrl,
            DefaultPrivacyPolicyUrl = settings?.DefaultPrivacyPolicyUrl,
            DashboardThemeJson = settings?.DashboardThemeJson,
            SettingsVersion = settings?.SettingsVersion ?? 0,
        };
    }
}

public sealed class UpdateSystemSettingsCommandHandler
    : ICommandHandler<UpdateSystemSettingsCommand>
{
    private readonly ICustomizationRepository _customizationRepo;
    private readonly IIdentityUnitOfWork _unitOfWork;

    public UpdateSystemSettingsCommandHandler(
        ICustomizationRepository customizationRepo,
        IIdentityUnitOfWork unitOfWork)
    {
        _customizationRepo = customizationRepo;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result> Handle(UpdateSystemSettingsCommand request, CancellationToken ct)
    {
        var settings = await _customizationRepo.GetSystemSettingsAsync(ct)
                       ?? new SystemSettings { Id = Guid.NewGuid() };

        if (request.DefaultThemeJson is not null) settings.DefaultThemeJson = request.DefaultThemeJson;
        if (request.LayoutCatalogJson is not null) settings.LayoutCatalogJson = request.LayoutCatalogJson;
        if (request.SlotRegistryJson is not null) settings.SlotRegistryJson = request.SlotRegistryJson;
        // Login branding defaults
        if (request.LoginBrandingJson is not null) settings.LoginBrandingJson = request.LoginBrandingJson;
        if (request.SlotConfigJson is not null) settings.SlotConfigJson = request.SlotConfigJson;
        if (request.DraftBrandingJson is not null) settings.DraftBrandingJson = request.DraftBrandingJson;
        if (request.DefaultCompanyName is not null) settings.DefaultCompanyName = request.DefaultCompanyName;
        if (request.DefaultLogoUrl is not null) settings.DefaultLogoUrl = request.DefaultLogoUrl;
        if (request.DefaultFaviconUrl is not null) settings.DefaultFaviconUrl = request.DefaultFaviconUrl;
        if (request.DefaultLoginHeadline is not null) settings.DefaultLoginHeadline = request.DefaultLoginHeadline;
        if (request.DefaultLoginSubtitle is not null) settings.DefaultLoginSubtitle = request.DefaultLoginSubtitle;
        if (request.DefaultPrimaryColor is not null) settings.DefaultPrimaryColor = request.DefaultPrimaryColor;
        if (request.DefaultSecondaryColor is not null) settings.DefaultSecondaryColor = request.DefaultSecondaryColor;
        if (request.DefaultTermsOfServiceUrl is not null) settings.DefaultTermsOfServiceUrl = request.DefaultTermsOfServiceUrl;
        if (request.DefaultPrivacyPolicyUrl is not null) settings.DefaultPrivacyPolicyUrl = request.DefaultPrivacyPolicyUrl;
        if (request.DashboardThemeJson is not null) settings.DashboardThemeJson = request.DashboardThemeJson;
        if (request.DraftDashboardThemeJson is not null) settings.DraftDashboardThemeJson = request.DraftDashboardThemeJson;

        await _customizationRepo.UpsertSystemSettingsAsync(settings, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}

// ═══════════════════════════════════════════════════════════
// ADMIN PREFERENCES (GET / UPDATE) — per-admin settings
// ═══════════════════════════════════════════════════════════

public sealed class GetMyAdminSettingsQueryHandler
    : IQueryHandler<GetMyAdminSettingsQuery, AdminSettingsResponse>
{
    private readonly IAdminRepository _adminRepository;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public GetMyAdminSettingsQueryHandler(
        IAdminRepository adminRepository,
        ICurrentUser currentUser,
        ILocalizer localizer)
    {
        _adminRepository = adminRepository;
        _currentUser = currentUser;
        _l = localizer;
    }

    public async Task<Result<AdminSettingsResponse>> Handle(
        GetMyAdminSettingsQuery request, CancellationToken ct)
    {
        var admin = await _adminRepository.GetByIdAsync(_currentUser.Id!.Value, ct);
        if (admin == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));

        return new AdminSettingsResponse
        {
            AdminSettingsJson = admin.AdminSettingsJson,
        };
    }
}

public sealed class UpdateMyAdminSettingsCommandHandler
    : ICommandHandler<UpdateMyAdminSettingsCommand>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public UpdateMyAdminSettingsCommandHandler(
        IAdminRepository adminRepository,
        IIdentityUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILocalizer localizer)
    {
        _adminRepository = adminRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _l = localizer;
    }

    public async Task<Result> Handle(UpdateMyAdminSettingsCommand request, CancellationToken ct)
    {
        var admin = await _adminRepository.GetByIdAsync(_currentUser.Id!.Value, ct);
        if (admin == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));

        admin.AdminSettingsJson = request.AdminSettingsJson;
        _adminRepository.Update(admin);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
