using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Services;
using Identity.Application.Validation;
using Identity.Domain.Entities;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Partial implementation of <see cref="UpdateCurrentTenantSettingsCommandHandler"/>.
/// </summary>
public sealed partial class UpdateCurrentTenantSettingsCommandHandler
{
    /// <summary>
    /// System admin save: route to system settings instead of tenant settings.
    /// Maps request fields → SystemSettings default fields.
    /// </summary>
    private async Task<Result> HandleSystemSettingsUpdate(
        UpdateCurrentTenantSettingsCommand request,
        CancellationToken ct
    )
    {
        if (
            _currentUser.TenantId.HasValue
            || _currentUser.ContextTenantId.HasValue
            || !AccountScopePolicyHelper.IsSystemProtectedAdmin(_currentUser)
            || !AccountScopePolicyHelper.HasPermission(_currentUser, "system_settings.update")
        )
        {
            return AccountScopePolicyHelper.Forbidden(_l);
        }

        var existingSys = await _customizationRepo.GetSystemSettingsAsync(ct);
        if (
            existingSys != null
            && request.RowVersion is { Length: > 0 }
            && existingSys.RowVersion is { Length: > 0 }
            && !existingSys.RowVersion.SequenceEqual(request.RowVersion)
        )
        {
            var conflictMsg = _l["entity.concurrencyConflict"];
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                string.IsNullOrWhiteSpace(conflictMsg)
                || conflictMsg == "entity.concurrencyConflict"
                    ? "System settings were modified by another operation. Please refresh and retry."
                    : conflictMsg
            );
        }

        var sysSettings = existingSys
            ?? new Identity.Domain.Entities.SystemSettings { Id = Guid.NewGuid() };

        // Map tenant branding fields → system default fields
        if (request.LogoUrl != null)
            sysSettings.DefaultLogoUrl = request.LogoUrl;
        if (request.PrimaryColor != null)
            sysSettings.DefaultPrimaryColor = request.PrimaryColor;
        if (request.CompanyName != null)
            sysSettings.DefaultCompanyName = request.CompanyName;
        if (request.SecondaryColor != null)
            sysSettings.DefaultSecondaryColor = request.SecondaryColor;
        if (request.FaviconUrl != null)
            sysSettings.DefaultFaviconUrl = request.FaviconUrl;
        if (request.LoginHeadline != null)
            sysSettings.DefaultLoginHeadline = request.LoginHeadline;
        if (request.LoginSubtitle != null)
            sysSettings.DefaultLoginSubtitle = request.LoginSubtitle;
        if (request.TermsOfServiceUrl != null)
            sysSettings.DefaultTermsOfServiceUrl = request.TermsOfServiceUrl;
        if (request.PrivacyPolicyUrl != null)
            sysSettings.DefaultPrivacyPolicyUrl = request.PrivacyPolicyUrl;

        // Customization system
        if (request.LoginBrandingJson != null)
            sysSettings.LoginBrandingJson = request.LoginBrandingJson;
        if (request.DraftBrandingJson != null)
            sysSettings.DraftBrandingJson = request.DraftBrandingJson;
        if (request.DashboardThemeJson != null)
        {
            sysSettings.DashboardThemeJson = DashboardThemeJsonValidator.ValidateAndSanitize(
                request.DashboardThemeJson,
                out _
            );
        }
        if (request.SlotConfigJson != null)
            sysSettings.SlotConfigJson = request.SlotConfigJson;
        if (request.DraftDashboardThemeJson != null)
        {
            // Same reasoning as the tenant branch above.
            sysSettings.DraftDashboardThemeJson = DashboardThemeJsonValidator.ValidateAndSanitize(
                request.DraftDashboardThemeJson,
                out _
            );
        }

        await _customizationRepo.UpsertSystemSettingsAsync(sysSettings, ct);
        sysSettings.AdvanceRowVersion();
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
                    ? "System settings were modified by another operation. Please refresh and retry."
                    : conflictMsg
            );
        }

        return Result.Success();
    }
}
