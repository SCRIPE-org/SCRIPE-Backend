using System.Text.RegularExpressions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.DashboardPreset;

// ═══════════════════════════════════════════════════════════
// SAVE CURRENT DASHBOARD AS PRESET
// ═══════════════════════════════════════════════════════════

/// <summary>
/// Executes the business operations for processing the <see cref="SaveDashboardPresetCommand"/> command.
/// Integrates with atomic database tracking changes, and ID parameter decryption checks, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed partial class SaveDashboardPresetCommandHandler
    : IRequestHandler<SaveDashboardPresetCommand, Result<string>>
{
    private readonly ICustomizationRepository _customizationRepo;
    private readonly ITenantRepository _tenantRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly IFeatureChecker? _featureChecker;
    private readonly IDistributedLock? _distributedLock;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<SaveDashboardPresetCommandHandler>? _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="SaveDashboardPresetCommandHandler"/> class.
    /// </summary>
    public SaveDashboardPresetCommandHandler(
        ICustomizationRepository customizationRepo,
        ITenantRepository tenantRepository,
        IIdEncryptionService idEncryption,
        IIdentityUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILocalizer localizer,
        IFeatureChecker? featureChecker = null,
        IDistributedLock? distributedLock = null,
        TimeProvider? timeProvider = null,
        ILogger<SaveDashboardPresetCommandHandler>? logger = null
    )
    {
        _customizationRepo = customizationRepo;
        _tenantRepository = tenantRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _l = localizer;
        _featureChecker = featureChecker;
        _distributedLock = distributedLock;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _logger = logger;
    }

    /// <summary>
    /// Handles the save dashboard preset operation.
    /// </summary>
    public async Task<Result<string>> Handle(
        SaveDashboardPresetCommand request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.EffectiveTenantId ?? _currentUser.TenantId;

        // Get the current tenant's DashboardThemeJson to snapshot
        string? themeDataJson = null;
        var maxSaved = -1;

        if (tenantId.HasValue)
        {
            if (!_currentUser.HasPermission("tenant_settings.update"))
            {
                return Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"] ?? "Forbidden");
            }

            if (_featureChecker != null)
            {
                var presetsEnabled = await _featureChecker.IsEnabledAsync(
                    tenantId.Value,
                    "Identity.DashboardBuilder.Presets.Enabled",
                    ct
                );
                if (!presetsEnabled)
                {
                    return Error.Forbidden(
                        ErrorCodes.FeatureDisabled,
                        "Dashboard presets are not enabled for your edition."
                    );
                }

                maxSaved = await _featureChecker.GetLimitAsync(
                    tenantId.Value,
                    "Identity.DashboardBuilder.Presets.MaxSaved",
                    ct
                );
            }

            var tenant = await _tenantRepository.GetByIdAsync(tenantId.Value, ["Settings"], ct);
            if (tenant?.Settings == null)
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));

            themeDataJson = tenant.Settings.DashboardThemeJson;
        }
        else
        {
            if (
                _currentUser.ContextTenantId.HasValue
                || !_currentUser.IsSystemProtectedAdmin
                || !_currentUser.HasPermission("system_settings.update")
            )
            {
                return Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"] ?? "Forbidden");
            }

            // System admin — snapshot system-level dashboard theme
            var sys = await _customizationRepo.GetSystemSettingsAsync(ct);
            themeDataJson = sys?.DashboardThemeJson;
        }

        if (string.IsNullOrEmpty(themeDataJson))
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["dashboardPreset.noThemeToSave"]
                    ?? "No dashboard theme configured to save as a preset."
            );

        var validatedTheme = Validation.DashboardThemeJsonValidator.TryValidateStrict(
            themeDataJson,
            nameof(Identity.Domain.Entities.DashboardPreset.ThemeDataJson)
        );
        if (!validatedTheme.IsValid || string.IsNullOrWhiteSpace(validatedTheme.SanitizedJson))
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                validatedTheme.ErrorMessage ?? "Invalid dashboard theme configuration."
            );
        }

        // Generate tenant-isolated slug bounded to 100 chars (F-SEC-016)
        const int maxSlugLength = 100;
        var presetId = Guid.NewGuid();
        var timestampSuffix = $"-{_timeProvider.GetUtcNow().UtcDateTime:yyyyMMddHHmmss}";
        var idSuffix = $"-{presetId.ToString("N")[..6]}";
        var tenantSuffix = tenantId.HasValue
            ? $"-{tenantId.Value.ToString("N")[..8]}"
            : string.Empty;
        var maxBaseLength =
            maxSlugLength - timestampSuffix.Length - idSuffix.Length - tenantSuffix.Length;
        var baseSlug = GenerateSlugBase(request.Name, maxBaseLength);
        var slug = $"{baseSlug}{timestampSuffix}{idSuffix}{tenantSuffix}";

        var preset = new Identity.Domain.Entities.DashboardPreset
        {
            Id = presetId,
            Name = request.Name,
            Slug = slug,
            Description = request.Description,
            Category = request.Category,
            AccentColor = request.AccentColor,
            TagsJson = request.TagsJson,
            ThemeDataJson = validatedTheme.SanitizedJson,
            IsSystem = false,
            TenantId = tenantId,
            CreatedByAdminId = _currentUser.Id!.Value,
            IsActive = true,
        };

        if (tenantId.HasValue)
        {
            var admissionLock = await DashboardPresetQuotaLockHelper.AcquireAsync(
                tenantId.Value,
                _distributedLock,
                ct
            );
            var lockTransferredToTransaction = false;
            var saveCompleted = false;
            try
            {
                using var criticalSectionCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                criticalSectionCts.CancelAfter(
                    DashboardPresetQuotaLockHelper.CriticalSectionTimeout
                );
                var lockCt = criticalSectionCts.Token;

                if (_unitOfWork.HasActiveTransaction)
                {
                    await _tenantRepository.LockTenantForQuotaAsync(tenantId.Value, lockCt);
                }

                if (maxSaved >= 0)
                {
                    var currentCount = await _customizationRepo.CountTenantPresetsAsync(
                        tenantId.Value,
                        lockCt
                    );
                    if (currentCount >= maxSaved)
                    {
                        return Error.Forbidden(
                            ErrorCodes.QuotaExceeded,
                            $"Maximum saved dashboard presets quota ({maxSaved}) reached."
                        );
                    }
                }

                await _customizationRepo.AddDashboardPresetAsync(preset, lockCt);
                await _unitOfWork.SaveChangesAsync(lockCt);
                saveCompleted = true;

                if (_unitOfWork.HasActiveTransaction)
                {
                    lockTransferredToTransaction = _unitOfWork.TryDeferDisposalUntilTransactionEnd(
                        admissionLock
                    );
                }
            }
            finally
            {
                if (!lockTransferredToTransaction)
                {
                    try
                    {
                        await admissionLock.DisposeAsync();
                    }
                    catch (Exception ex) when (saveCompleted)
                    {
                        _logger?.LogWarning(
                            ex,
                            "Failed to release dashboard preset quota admission lock for tenant {TenantId} after preset save succeeded.",
                            tenantId.Value
                        );
                    }
                }
            }
        }
        else
        {
            await _customizationRepo.AddDashboardPresetAsync(preset, ct);
            await _unitOfWork.SaveChangesAsync(ct);
        }

        return _idEncryption.Encrypt(preset.Id);
    }

    private static string GenerateSlugBase(string name, int maxLength)
    {
        var slug = name.ToLowerInvariant();
        slug = MyRegex().Replace(slug, "");
        slug = MyRegex1().Replace(slug, "-");
        slug = MyRegex2().Replace(slug, "-").Trim('-');
        if (string.IsNullOrEmpty(slug))
        {
            slug = "preset";
        }

        if (slug.Length > maxLength)
        {
            slug = slug[..maxLength].TrimEnd('-');
            if (string.IsNullOrEmpty(slug))
            {
                slug = "preset";
            }
        }

        return slug;
    }

    [GeneratedRegex(@"[^a-z0-9\s-]")]
    private static partial Regex MyRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex MyRegex1();

    [GeneratedRegex(@"-+")]
    private static partial Regex MyRegex2();
}
