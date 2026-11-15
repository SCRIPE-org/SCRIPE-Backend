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

        if (request.DefaultThemeJson is not null)
            settings.DefaultThemeJson = request.DefaultThemeJson;
        if (request.LayoutCatalogJson is not null)
            settings.LayoutCatalogJson = request.LayoutCatalogJson;
        if (request.SlotRegistryJson is not null)
            settings.SlotRegistryJson = request.SlotRegistryJson;
        // Login branding defaults
        if (request.LoginBrandingJson is not null)
            settings.LoginBrandingJson = request.LoginBrandingJson;
        if (request.SlotConfigJson is not null)
            settings.SlotConfigJson = request.SlotConfigJson;
        if (request.DraftBrandingJson is not null)
            settings.DraftBrandingJson = request.DraftBrandingJson;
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
        if (request.DashboardThemeJson is not null)
            settings.DashboardThemeJson = request.DashboardThemeJson;
        if (request.DraftDashboardThemeJson is not null)
        {
            // Sanitised on write — the draft reaches a CSS sink once published.
            settings.DraftDashboardThemeJson = DashboardThemeJsonValidator.ValidateAndSanitize(
                request.DraftDashboardThemeJson,
                out _
            );
        }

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
