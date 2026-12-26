using System.Text.Json;
using System.Text.Json.Nodes;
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

        // Customization system (validated & sanitized)
        if (
            BrandingJsonSanitizer.ValidateAndApplyObjectJson(
                request.LoginBrandingJson,
                nameof(request.LoginBrandingJson),
                20000,
                v => sysSettings.LoginBrandingJson = v
            ) is
            { } loginErr
        )
            return loginErr;
        if (
            BrandingJsonSanitizer.ValidateAndApplyObjectJson(
                request.DraftBrandingJson,
                nameof(request.DraftBrandingJson),
                20000,
                v => sysSettings.DraftBrandingJson = v
            ) is
            { } draftErr
        )
            return draftErr;
        if (
            BrandingJsonSanitizer.ValidateAndApplyThemeJson(
                request.DashboardThemeJson,
                nameof(request.DashboardThemeJson),
                v => sysSettings.DashboardThemeJson = v
            ) is
            { } themeErr
        )
            return themeErr;
        if (
            BrandingJsonSanitizer.ValidateAndApplyObjectJson(
                request.SlotConfigJson,
                nameof(request.SlotConfigJson),
                10000,
                v => sysSettings.SlotConfigJson = v
            ) is
            { } slotErr
        )
            return slotErr;
        if (
            BrandingJsonSanitizer.ValidateAndApplyThemeJson(
                request.DraftDashboardThemeJson,
                nameof(request.DraftDashboardThemeJson),
                v => sysSettings.DraftDashboardThemeJson = v
            ) is
            { } draftThemeErr
        )
            return draftThemeErr;

        // Merge typed tenant display defaults into the retained SystemSettings.DashboardThemeJson
        // payload (preserving existing keys, zero SystemSettings schema change).
        if (MergeSystemTypedDisplayDefaults(sysSettings, request) is { } typedDefaultsErr)
            return typedDefaultsErr;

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

    private static Error? MergeSystemTypedDisplayDefaults(
        SystemSettings sysSettings,
        UpdateCurrentTenantSettingsCommand request
    )
    {
        if (
            request.DefaultThemeMode is null
            && request.DefaultLanguage is null
            && !request.DefaultSidebarCollapsed.HasValue
        )
        {
            return null;
        }

        string? normalizedTheme = null;
        if (request.DefaultThemeMode is not null)
        {
            normalizedTheme = TenantDisplayDefaultsHelper.NormalizeThemeMode(
                request.DefaultThemeMode
            );
            if (normalizedTheme is null)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Invalid DefaultThemeMode. Allowed values: light, dark, system."
                );
            }
        }

        string? normalizedLang = null;
        if (request.DefaultLanguage is not null)
        {
            normalizedLang = TenantDisplayDefaultsHelper.NormalizeLanguage(request.DefaultLanguage);
            if (normalizedLang is null)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Invalid DefaultLanguage. Allowed values: en, ar."
                );
            }
        }

        JsonObject root;
        if (string.IsNullOrWhiteSpace(sysSettings.DashboardThemeJson))
        {
            root = new JsonObject();
        }
        else
        {
            try
            {
                root =
                    JsonNode.Parse(sysSettings.DashboardThemeJson) as JsonObject
                    ?? new JsonObject();
            }
            catch (JsonException)
            {
                root = new JsonObject();
            }
        }

        if (normalizedTheme is not null)
            root["theme"] = normalizedTheme;
        if (normalizedLang is not null)
            root["language"] = normalizedLang;
        if (request.DefaultSidebarCollapsed.HasValue)
            root["sidebarCollapsed"] = request.DefaultSidebarCollapsed.Value;

        return BrandingJsonSanitizer.ValidateAndApplyThemeJson(
            root.ToJsonString(),
            nameof(sysSettings.DashboardThemeJson),
            v => sysSettings.DashboardThemeJson = v
        );
    }
}
