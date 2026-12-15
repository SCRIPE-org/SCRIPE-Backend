using System.Text.Json;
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
/// Executes the business operations for processing the <see cref="UpdateCurrentAdminSettingsCommand"/> command.
/// Enforces tenant <c>AllowAdminThemeOverride</c> policy, <c>AllowedAdminSettingsJson</c> key whitelist,
/// impersonation lockdown, and strict <see cref="DashboardThemeJsonValidator"/> sanitization.
/// </summary>
public sealed class UpdateCurrentAdminSettingsCommandHandler
    : IRequestHandler<UpdateCurrentAdminSettingsCommand, Result>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly ITenantRepository? _tenantRepository;
    private readonly IFeatureChecker? _featureChecker;

    /// <summary>
    /// Initializes a new instance of <see cref="UpdateCurrentAdminSettingsCommandHandler"/>.
    /// </summary>
    public UpdateCurrentAdminSettingsCommandHandler(
        IAdminRepository adminRepository,
        IIdentityUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILocalizer localizer,
        ITenantRepository? tenantRepository = null,
        IFeatureChecker? featureChecker = null
    )
    {
        _adminRepository = adminRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _l = localizer;
        _tenantRepository = tenantRepository;
        _featureChecker = featureChecker;
    }

    /// <summary>
    /// Updates personalization settings JSON for the currently authenticated administrator.
    /// </summary>
    public async Task<Result> Handle(
        UpdateCurrentAdminSettingsCommand request,
        CancellationToken ct
    )
    {
        if (_currentUser.IsImpersonating)
        {
            return Error.Forbidden(ErrorCodes.Forbidden, _l["auth.impersonationWriteForbidden"]);
        }

        if (_currentUser.Id is not Guid adminId || adminId == Guid.Empty)
        {
            return Error.Unauthorized(ErrorCodes.Unauthorized, _l["auth.notAuthenticated"]);
        }

        var admin = await _adminRepository.GetByIdTrackedIgnoreFiltersAsync(adminId, ct);
        if (admin == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));

        var targetTenantId = _currentUser.EffectiveTenantId ?? _currentUser.TenantId;
        if (targetTenantId.HasValue)
        {
            if (_featureChecker != null)
            {
                var overrideEnabled = await _featureChecker.IsEnabledAsync(
                    targetTenantId.Value,
                    "Identity.DashboardBuilder.AdminOverride.Enabled",
                    ct
                );
                if (!overrideEnabled)
                {
                    return Error.Forbidden(
                        ErrorCodes.FeatureDisabled,
                        "Administrator theme override is not enabled for this tenant's edition."
                    );
                }
            }

            if (_tenantRepository != null)
            {
                var tenant = await _tenantRepository.GetByIdWithSettingsReadOnlyAsync(
                    targetTenantId.Value,
                    ct
                );
                if (tenant?.Settings != null)
                {
                    if (!tenant.Settings.AllowAdminThemeOverride)
                    {
                        return Error.Forbidden(
                            ErrorCodes.Forbidden,
                            "Administrator theme override has been disabled by your organization."
                        );
                    }

                    if (
                        !string.IsNullOrWhiteSpace(request.AdminSettingsJson)
                        && !string.IsNullOrWhiteSpace(tenant.Settings.AllowedAdminSettingsJson)
                        && !AreKeysPermittedByWhitelist(
                            request.AdminSettingsJson,
                            tenant.Settings.AllowedAdminSettingsJson,
                            out var disallowedKey
                        )
                    )
                    {
                        return Error.Forbidden(
                            ErrorCodes.Forbidden,
                            $"Setting '{disallowedKey}' is not allowed by your tenant's administrator override policy."
                        );
                    }
                }
            }
        }

        string? sanitizedSettingsJson = null;
        if (request.AdminSettingsJson != null)
        {
            var validationResult = DashboardThemeJsonValidator.TryValidateStrict(
                request.AdminSettingsJson,
                nameof(request.AdminSettingsJson),
                maxLength: 10000
            );
            if (!validationResult.IsValid)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    validationResult.ErrorMessage ?? "Invalid admin settings JSON."
                );
            }
            sanitizedSettingsJson = validationResult.SanitizedJson;
            if (sanitizedSettingsJson is { Length: > 10000 })
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Administrator settings exceed the stored size limit after sanitization."
                );
            }
        }

        if (
            request.RowVersion is { Length: > 0 }
            && admin.RowVersion is { Length: > 0 }
            && !admin.RowVersion.SequenceEqual(request.RowVersion)
        )
        {
            var conflictMsg = _l["entity.concurrencyConflict"];
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                string.IsNullOrWhiteSpace(conflictMsg)
                || conflictMsg == "entity.concurrencyConflict"
                    ? "The administrator settings were modified by another operation. Please refresh and retry."
                    : conflictMsg
            );
        }

        admin.UpdateAdminSettings(sanitizedSettingsJson);
        _adminRepository.Update(admin);
        admin.AdvanceRowVersion();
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
                    ? "The administrator settings were modified by another operation. Please refresh and retry."
                    : conflictMsg
            );
        }

        return Result.Success();
    }

    private static bool AreKeysPermittedByWhitelist(
        string adminSettingsJson,
        string allowedAdminSettingsJson,
        out string? disallowedKey
    )
    {
        disallowedKey = null;
        HashSet<string> allowed;
        try
        {
            using var allowDoc = JsonDocument.Parse(allowedAdminSettingsJson);
            JsonElement arrayElement;
            if (allowDoc.RootElement.ValueKind == JsonValueKind.Array)
            {
                arrayElement = allowDoc.RootElement;
            }
            else if (
                allowDoc.RootElement.ValueKind == JsonValueKind.Object
                && allowDoc.RootElement.TryGetProperty("allowedPaths", out var legacyPaths)
                && legacyPaths.ValueKind == JsonValueKind.Array
            )
            {
                arrayElement = legacyPaths;
            }
            else
            {
                disallowedKey = "*";
                return false;
            }

            if (arrayElement.GetArrayLength() == 0)
            {
                return true;
            }

            allowed = new HashSet<string>(StringComparer.Ordinal);
            foreach (var entry in arrayElement.EnumerateArray())
            {
                if (entry.ValueKind != JsonValueKind.String || entry.GetString() is not { } path)
                {
                    disallowedKey = "*";
                    return false;
                }
                allowed.Add(path);
            }
        }
        catch
        {
            disallowedKey = "*";
            return false;
        }

        try
        {
            using var doc = JsonDocument.Parse(adminSettingsJson);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                disallowedKey = "*";
                return false;
            }

            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                if (!allowed.Contains(prop.Name))
                {
                    disallowedKey = prop.Name;
                    return false;
                }
            }

            return true;
        }
        catch
        {
            disallowedKey = "*";
            return false;
        }
    }
}
