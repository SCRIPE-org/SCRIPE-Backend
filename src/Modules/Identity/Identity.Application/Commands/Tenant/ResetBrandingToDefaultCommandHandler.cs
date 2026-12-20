using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Services;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Handler for ResetBrandingToDefaultCommand — resets draft branding to a known baseline.
/// </summary>
public sealed class ResetBrandingToDefaultCommandHandler
    : IRequestHandler<ResetBrandingToDefaultCommand, Result>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly ICustomizationRepository _customizationRepo;
    private readonly ILoginThemeRepository _themeRepo;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of the <see cref="ResetBrandingToDefaultCommandHandler"/> class.
    /// </summary>
    public ResetBrandingToDefaultCommandHandler(
        ITenantRepository tenantRepository,
        ICustomizationRepository customizationRepo,
        ILoginThemeRepository themeRepo,
        IIdentityUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILocalizer localizer
    )
    {
        _tenantRepository = tenantRepository;
        _customizationRepo = customizationRepo;
        _themeRepo = themeRepo;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _l = localizer;
    }

    /// <summary>
    /// Handles the reset branding to default operation.
    /// </summary>
    public async Task<Result> Handle(ResetBrandingToDefaultCommand request, CancellationToken ct)
    {
        if (_currentUser.IsImpersonating)
        {
            return Error.Forbidden(
                ErrorCodes.ImpersonationWriteForbidden,
                "Draft branding cannot be reset while impersonating another administrator."
            );
        }

        var tenantId = _currentUser.TenantId;

        // ── System Admin ──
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

            return await HandleSystemReset(request.Type, ct);
        }

        // ── Tenant Admin ──
        return await HandleTenantReset(tenantId.Value, request.Type, ct);
    }

    private async Task<Result> HandleSystemReset(ResetType type, CancellationToken ct)
    {
        var sys = await _customizationRepo.GetSystemSettingsAsync(ct)
            ?? new Identity.Domain.Entities.SystemSettings { Id = Guid.NewGuid() };

        var previousSystemDrafts = SettingsAuditSnapshotHelper.BuildDraftBrandingSnapshot(
            scope: "system",
            draftBrandingJson: sys.DraftBrandingJson,
            draftDashboardThemeJson: sys.DraftDashboardThemeJson,
            includeDashboardThemeField: true
        );

        switch (type)
        {
            case ResetType.Published:
                // Revert draft to current live branding
                sys.DraftBrandingJson = sys.LoginBrandingJson;
                break;

            case ResetType.FactoryDefault:
                // Load the factory default theme (scripe-default slug)
                var defaultTheme = await _themeRepo.GetBySlugAsync("scripe-default", ct);
                sys.DraftBrandingJson = defaultTheme?.ThemeDataJson;
                break;

            case ResetType.GlobalDefault:
                // System admin doesn't have a "global default" above them — treat as Published
                sys.DraftBrandingJson = sys.LoginBrandingJson;
                break;

            default:
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    _l["tenant.invalidResetType"] ?? "Invalid reset type."
                );
        }

        await _customizationRepo.UpsertSystemSettingsAsync(sys, ct);
        if (_currentUser.Id is { } adminId && adminId != Guid.Empty)
        {
            await _customizationRepo.AddAuditLogAsync(
                new Identity.Domain.Entities.SettingsAuditLog
                {
                    Id = Guid.NewGuid(),
                    TenantId = null,
                    ChangedByAdminId = adminId,
                    ChangeType = $"system_reset-{type.ToString().ToLowerInvariant()}",
                    PreviousValueJson = previousSystemDrafts,
                    NewValueJson = SettingsAuditSnapshotHelper.BuildDraftBrandingSnapshot(
                        scope: "system",
                        draftBrandingJson: sys.DraftBrandingJson,
                        draftDashboardThemeJson: sys.DraftDashboardThemeJson,
                        includeDashboardThemeField: true
                    ),
                    VersionNumber = sys.SettingsVersion,
                    ChangedAt = DateTime.UtcNow,
                },
                ct
            );
        }
        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }

    private async Task<Result> HandleTenantReset(
        Guid tenantId,
        ResetType type,
        CancellationToken ct
    )
    {
        var tenant = await _tenantRepository.GetByIdAsync(tenantId, ["Settings"], ct);
        if (tenant?.Settings == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));

        var settings = tenant.Settings;

        var previousTenantDrafts = SettingsAuditSnapshotHelper.BuildDraftBrandingSnapshot(
            scope: "tenant",
            draftBrandingJson: settings.DraftBrandingJson,
            draftAuthPagesBrandingJson: settings.DraftAuthPagesBrandingJson,
            draftDashboardThemeJson: settings.DraftDashboardThemeJson,
            includeAuthPagesField: true,
            includeDashboardThemeField: true
        );

        switch (type)
        {
            case ResetType.Published:
                // Revert draft to what's currently live
                settings.DraftBrandingJson = settings.LoginBrandingJson;
                settings.DraftAuthPagesBrandingJson = settings.AuthPagesBrandingJson;
                break;

            case ResetType.GlobalDefault:
                // Copy system defaults into draft
                var sys = await _customizationRepo.GetSystemSettingsAsync(ct);
                settings.DraftBrandingJson = sys?.LoginBrandingJson;
                settings.DraftAuthPagesBrandingJson = null;
                break;

            case ResetType.FactoryDefault:
                // Load factory theme
                var defaultTheme = await _themeRepo.GetBySlugAsync("scripe-default", ct);
                settings.DraftBrandingJson = defaultTheme?.ThemeDataJson;
                settings.DraftAuthPagesBrandingJson = null;
                break;

            default:
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    _l["tenant.invalidResetType"] ?? "Invalid reset type."
                );
        }

        // Write audit log
        await _customizationRepo.AddAuditLogAsync(
            new Identity.Domain.Entities.SettingsAuditLog
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                ChangedByAdminId = _currentUser.Id!.Value,
                ChangeType = $"reset-{type.ToString().ToLower()}",
                PreviousValueJson = previousTenantDrafts,
                NewValueJson = SettingsAuditSnapshotHelper.BuildDraftBrandingSnapshot(
                    scope: "tenant",
                    draftBrandingJson: settings.DraftBrandingJson,
                    draftAuthPagesBrandingJson: settings.DraftAuthPagesBrandingJson,
                    draftDashboardThemeJson: settings.DraftDashboardThemeJson,
                    includeAuthPagesField: true,
                    includeDashboardThemeField: true
                ),
                VersionNumber = settings.SettingsVersion,
                ChangedAt = DateTime.UtcNow,
            },
            ct
        );

        _tenantRepository.Update(tenant);
        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
