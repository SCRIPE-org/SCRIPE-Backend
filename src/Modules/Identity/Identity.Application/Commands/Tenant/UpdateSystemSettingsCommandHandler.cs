using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Tenant;
using Identity.Application.Validation;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Executes the business operations for processing the <see cref="UpdateSystemSettingsCommand"/>.
/// Integrates with atomic database tracking changes to validate rules, update records, and persist changes.
/// </summary>
public sealed class UpdateSystemSettingsCommandHandler
    : IRequestHandler<UpdateSystemSettingsCommand, Result>
{
    private readonly ICustomizationRepository _customizationRepo;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;

    /// <summary>
    /// Initializes a new instance of <see cref="UpdateSystemSettingsCommandHandler"/>.
    /// </summary>
    public UpdateSystemSettingsCommandHandler(
        ICustomizationRepository customizationRepo,
        IIdentityUnitOfWork unitOfWork,
        ICurrentUser currentUser
    )
    {
        _customizationRepo = customizationRepo;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    /// <summary>
    /// Updates global system customization and branding default settings.
    /// </summary>
    public async Task<Result> Handle(UpdateSystemSettingsCommand request, CancellationToken ct)
    {
        if (_currentUser.IsImpersonating)
        {
            return Error.Forbidden(
                ErrorCodes.ImpersonationWriteForbidden,
                "Global system settings cannot be modified while impersonating another administrator."
            );
        }

        if (
            _currentUser.TenantId.HasValue
            || _currentUser.ContextTenantId.HasValue
            || _currentUser.EffectiveTenantId.HasValue
            || (
                !_currentUser.IsSystemProtectedAdmin
                && !_currentUser.HasPermission("system_settings.update")
            )
        )
        {
            return Error.Forbidden(
                "SystemSettings.PlatformAdminRequired",
                "Global system settings can only be updated by platform administrators without a tenant context."
            );
        }

        var existingSettings = await _customizationRepo.GetSystemSettingsAsync(ct);
        if (
            existingSettings != null
            && request.RowVersion is { Length: > 0 }
            && existingSettings.RowVersion is { Length: > 0 }
            && !existingSettings.RowVersion.SequenceEqual(request.RowVersion)
        )
        {
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                "System settings were modified by another operation. Please refresh and retry."
            );
        }

        var settings = existingSettings ?? new SystemSettings { Id = Guid.NewGuid() };

        if (
            BrandingJsonSanitizer.ValidateAndApplyObjectJson(
                request.DefaultThemeJson,
                nameof(request.DefaultThemeJson),
                20000,
                v => settings.DefaultThemeJson = v
            ) is
            { } defaultThemeErr
        )
            return defaultThemeErr;
        if (
            BrandingJsonSanitizer.ValidateAndApplyArrayJson(
                request.LayoutCatalogJson,
                nameof(request.LayoutCatalogJson),
                20000,
                v => settings.LayoutCatalogJson = v
            ) is
            { } catalogErr
        )
            return catalogErr;
        if (
            BrandingJsonSanitizer.ValidateAndApplyObjectJson(
                request.SlotRegistryJson,
                nameof(request.SlotRegistryJson),
                20000,
                v => settings.SlotRegistryJson = v
            ) is
            { } slotRegistryErr
        )
            return slotRegistryErr;
        // Login branding defaults
        if (
            BrandingJsonSanitizer.ValidateAndApplyObjectJson(
                request.LoginBrandingJson,
                nameof(request.LoginBrandingJson),
                20000,
                v => settings.LoginBrandingJson = v
            ) is
            { } loginErr
        )
            return loginErr;
        if (
            BrandingJsonSanitizer.ValidateAndApplyObjectJson(
                request.SlotConfigJson,
                nameof(request.SlotConfigJson),
                10000,
                v => settings.SlotConfigJson = v
            ) is
            { } slotErr
        )
            return slotErr;
        if (
            BrandingJsonSanitizer.ValidateAndApplyObjectJson(
                request.DraftBrandingJson,
                nameof(request.DraftBrandingJson),
                20000,
                v => settings.DraftBrandingJson = v
            ) is
            { } draftErr
        )
            return draftErr;
        if (request.DefaultCompanyName is not null)
            settings.DefaultCompanyName = request.DefaultCompanyName;
        if (request.DefaultLogoUrl is not null)
            settings.DefaultLogoUrl = request.DefaultLogoUrl;
        if (request.DefaultFaviconUrl is not null)
            settings.DefaultFaviconUrl = request.DefaultFaviconUrl;
        if (request.DefaultLoginHeadline is not null)
            settings.DefaultLoginHeadline = request.DefaultLoginHeadline;
        if (request.DefaultLoginSubtitle is not null)
            settings.DefaultLoginSubtitle = request.DefaultLoginSubtitle;
        if (request.DefaultPrimaryColor is not null)
            settings.DefaultPrimaryColor = request.DefaultPrimaryColor;
        if (request.DefaultSecondaryColor is not null)
            settings.DefaultSecondaryColor = request.DefaultSecondaryColor;
        if (request.DefaultTermsOfServiceUrl is not null)
            settings.DefaultTermsOfServiceUrl = request.DefaultTermsOfServiceUrl;
        if (request.DefaultPrivacyPolicyUrl is not null)
            settings.DefaultPrivacyPolicyUrl = request.DefaultPrivacyPolicyUrl;
        if (
            BrandingJsonSanitizer.ValidateAndApplyThemeJson(
                request.DashboardThemeJson,
                nameof(request.DashboardThemeJson),
                v => settings.DashboardThemeJson = v
            ) is
            { } themeErr
        )
            return themeErr;
        if (
            BrandingJsonSanitizer.ValidateAndApplyThemeJson(
                request.DraftDashboardThemeJson,
                nameof(request.DraftDashboardThemeJson),
                v => settings.DraftDashboardThemeJson = v
            ) is
            { } draftThemeErr
        )
            return draftThemeErr;

        await _customizationRepo.UpsertSystemSettingsAsync(settings, ct);
        settings.AdvanceRowVersion();
        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (ex.GetType().Name == "DbUpdateConcurrencyException")
        {
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                "System settings were modified by another operation. Please refresh and retry."
            );
        }

        return Result.Success();
    }
}
