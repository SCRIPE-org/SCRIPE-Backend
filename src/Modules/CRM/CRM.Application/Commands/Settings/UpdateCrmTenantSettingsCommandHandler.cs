using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Commercial;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using CRM.Application.DTOs.Settings;
using CRM.Application.Queries.Settings;
using CRM.Domain.Interfaces;

namespace CRM.Application.Commands.Settings;

/// <summary>
/// Handler for UpdateCrmTenantSettingsCommand. Persists tenant-wide CRM configuration changes across all 4 domains.
/// </summary>
public sealed partial class UpdateCrmTenantSettingsCommandHandler
    : IRequestHandler<UpdateCrmTenantSettingsCommand, Result<CrmSettingsResponseDto>>
{
    private static readonly HashSet<string> SupportedCurrencies = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        "SAR",
        "EGP",
        "USD",
        "EUR",
        "AED",
        "GBP",
        "KWD",
        "QAR",
        "BHD",
        "OMR",
    };

    private static readonly HashSet<string> AllowedVisibilityDefaults = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        "own",
        "team",
        "tenant_all",
    };

    private readonly ICrmSettingsRepository _settingsRepository;
    private readonly ICurrentUser _currentUser;
    private readonly ICurrencyExchangeService? _currencyExchangeService;
    private readonly ICommercialCapabilityResolver? _capabilityResolver;
    private readonly IIdEncryptionService? _idEncryption;
    private readonly ICrmTenantTeamLookupReader? _tenantTeamLookupReader;

    /// <summary>
    /// Initializes a new instance of UpdateCrmTenantSettingsCommandHandler.
    /// </summary>
    public UpdateCrmTenantSettingsCommandHandler(
        ICrmSettingsRepository settingsRepository,
        ICurrentUser currentUser,
        ICurrencyExchangeService? currencyExchangeService = null,
        ICommercialCapabilityResolver? capabilityResolver = null,
        IIdEncryptionService? idEncryption = null,
        ICrmTenantTeamLookupReader? tenantTeamLookupReader = null
    )
    {
        _settingsRepository = settingsRepository;
        _currentUser = currentUser;
        _currencyExchangeService = currencyExchangeService;
        _capabilityResolver = capabilityResolver;
        _idEncryption = idEncryption;
        _tenantTeamLookupReader = tenantTeamLookupReader;
    }

    /// <summary>
    /// Validates and persists updates to the tenant's CRM settings.
    /// </summary>
    public async Task<Result<CrmSettingsResponseDto>> Handle(
        UpdateCrmTenantSettingsCommand request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return Error.Forbidden(
                "CRM_TENANT_CONTEXT_REQUIRED",
                "A valid tenant context is required."
            );
        }

        if (
            !_currentUser.IsSystemProtectedAdmin
            && !_currentUser.HasPermission("crm.settings.manage")
        )
        {
            return Error.Forbidden(
                "CRM_FORBIDDEN",
                "Missing required permission: crm.settings.manage."
            );
        }

        var baseCurr = (request.BaseCurrencyCode ?? "SAR").Trim().ToUpperInvariant();
        var dealCurr = (request.DefaultDealCurrencyCode ?? baseCurr).Trim().ToUpperInvariant();

        if (!SupportedCurrencies.Contains(baseCurr))
        {
            return Error.Validation(
                "CRM_INVALID_BASE_CURRENCY",
                $"Unsupported base currency '{baseCurr}'."
            );
        }

        if (!SupportedCurrencies.Contains(dealCurr))
        {
            return Error.Validation(
                "CRM_INVALID_DEAL_CURRENCY",
                $"Unsupported default deal currency '{dealCurr}'."
            );
        }

        var strictness =
            string.Equals(
                request.StageGateStrictness,
                "advisory",
                StringComparison.OrdinalIgnoreCase
            )
                ? "advisory"
            : string.Equals(
                request.StageGateStrictness,
                "custom",
                StringComparison.OrdinalIgnoreCase
            )
                ? "custom"
            : "strict";

        var tenantSettings = await _settingsRepository.GetOrCreateTenantSettingsAsync(
            tenantId.Value,
            ct
        );

        if (
            !string.IsNullOrWhiteSpace(request.ExpectedRowVersion)
            && tenantSettings.RowVersion is { Length: > 0 }
        )
        {
            var currentRowVersion = Convert.ToBase64String(tenantSettings.RowVersion);
            if (
                !string.Equals(
                    currentRowVersion,
                    request.ExpectedRowVersion.Trim(),
                    StringComparison.Ordinal
                )
            )
            {
                return Error.Conflict(
                    "CRM_CONCURRENCY_CONFLICT",
                    "The tenant CRM settings were modified by another administrator. Please reload and try again."
                );
            }
        }

        tenantSettings.BaseCurrencyCode = baseCurr;
        tenantSettings.DefaultDealCurrencyCode = dealCurr;
        tenantSettings.AutoConvertAmountsToBase = request.AutoConvertAmountsToBase;
        tenantSettings.ShowDualCurrencyBadges = request.ShowDualCurrencyBadges;
        tenantSettings.AllowUserCurrencyOverride = request.AllowUserCurrencyOverride;
        tenantSettings.SnapshotExchangeRateOnDealCreation =
            request.SnapshotExchangeRateOnDealCreation;
        tenantSettings.StageGateStrictness = strictness;
        tenantSettings.RequireVerifiedPartyOnProposal = request.RequireVerifiedPartyOnProposal;
        tenantSettings.RequireCloseNotesOnWin = request.RequireCloseNotesOnWin;
        tenantSettings.DefaultLeadSource = string.IsNullOrWhiteSpace(request.DefaultLeadSource)
            ? "Inbound"
            : request.DefaultLeadSource.Trim();
        tenantSettings.SlaLeadResponseHours = Math.Clamp(request.SlaLeadResponseHours, 1, 720);
        tenantSettings.StalledDealThresholdDays = Math.Clamp(
            request.StalledDealThresholdDays,
            1,
            365
        );
        tenantSettings.DuplicateDetectionMode = string.IsNullOrWhiteSpace(
            request.DuplicateDetectionMode
        )
            ? "strict"
            : request.DuplicateDetectionMode.Trim().ToLowerInvariant();
        tenantSettings.LeadAutoAssignmentRule = string.IsNullOrWhiteSpace(
            request.LeadAutoAssignmentRule
        )
            ? "round_robin"
            : request.LeadAutoAssignmentRule.Trim().ToLowerInvariant();
        tenantSettings.EnableCatalogPricingQuoteHandoff = request.EnableCatalogPricingQuoteHandoff;
        tenantSettings.EnableVenueAcademyCommercialHandoff =
            request.EnableVenueAcademyCommercialHandoff;
        tenantSettings.AutoCreateWorkItemsOnStageMove = request.AutoCreateWorkItemsOnStageMove;
        tenantSettings.DefaultCommunicationChannel = string.IsNullOrWhiteSpace(
            request.DefaultCommunicationChannel
        )
            ? "email"
            : request.DefaultCommunicationChannel.Trim().ToLowerInvariant();
        tenantSettings.AutoSyncPartyKernelOnConvert = request.AutoSyncPartyKernelOnConvert;
        tenantSettings.DefaultDealViewMode = string.IsNullOrWhiteSpace(request.DefaultDealViewMode)
            ? "Kanban"
            : request.DefaultDealViewMode.Trim();
        tenantSettings.DefaultPipelineCode = string.IsNullOrWhiteSpace(request.DefaultPipelineCode)
            ? "default"
            : request.DefaultPipelineCode.Trim();
        tenantSettings.CardDensity = string.Equals(
            request.CardDensity,
            "Compact",
            StringComparison.OrdinalIgnoreCase
        )
            ? "Compact"
            : "Comfortable";

        if (!string.IsNullOrWhiteSpace(request.LeadVisibilityDefault))
        {
            var normalized = request.LeadVisibilityDefault.Trim().ToLowerInvariant();
            if (!AllowedVisibilityDefaults.Contains(normalized))
                return Error.Validation("CRM_INVALID_VISIBILITY_DEFAULT", $"Unsupported lead visibility default '{normalized}'.");
            tenantSettings.LeadVisibilityDefault = normalized;
        }

        if (!string.IsNullOrWhiteSpace(request.OpportunityVisibilityDefault))
        {
            var normalized = request.OpportunityVisibilityDefault.Trim().ToLowerInvariant();
            if (!AllowedVisibilityDefaults.Contains(normalized))
                return Error.Validation("CRM_INVALID_VISIBILITY_DEFAULT", $"Unsupported opportunity visibility default '{normalized}'.");
            tenantSettings.OpportunityVisibilityDefault = normalized;
        }

        if (!string.IsNullOrWhiteSpace(request.AccountVisibilityDefault))
        {
            var normalized = request.AccountVisibilityDefault.Trim().ToLowerInvariant();
            if (!AllowedVisibilityDefaults.Contains(normalized))
                return Error.Validation("CRM_INVALID_VISIBILITY_DEFAULT", $"Unsupported account visibility default '{normalized}'.");
            tenantSettings.AccountVisibilityDefault = normalized;
        }

        if (!string.IsNullOrWhiteSpace(request.ContactVisibilityDefault))
        {
            var normalized = request.ContactVisibilityDefault.Trim().ToLowerInvariant();
            if (!AllowedVisibilityDefaults.Contains(normalized))
                return Error.Validation("CRM_INVALID_VISIBILITY_DEFAULT", $"Unsupported contact visibility default '{normalized}'.");
            tenantSettings.ContactVisibilityDefault = normalized;
        }

        if (!string.IsNullOrWhiteSpace(request.ActivityVisibilityDefault))
        {
            var normalized = request.ActivityVisibilityDefault.Trim().ToLowerInvariant();
            if (!AllowedVisibilityDefaults.Contains(normalized))
                return Error.Validation("CRM_INVALID_VISIBILITY_DEFAULT", $"Unsupported activity visibility default '{normalized}'.");
            tenantSettings.ActivityVisibilityDefault = normalized;
        }

        if (request.DefaultInboundTeamId is not null)
        {
            if (string.IsNullOrWhiteSpace(request.DefaultInboundTeamId))
            {
                tenantSettings.DefaultInboundTeamId = null;
            }
            else
            {
                Guid resolvedTeamId;
                var decryptedTeamId = _idEncryption?.TryDecrypt(request.DefaultInboundTeamId.Trim());
                if (decryptedTeamId.HasValue && decryptedTeamId.Value != Guid.Empty)
                {
                    resolvedTeamId = decryptedTeamId.Value;
                }
                else if (Guid.TryParse(request.DefaultInboundTeamId.Trim(), out var parsedTeamId) && parsedTeamId != Guid.Empty)
                {
                    resolvedTeamId = parsedTeamId;
                }
                else
                {
                    return Error.Validation("CRM_INVALID_TEAM_ID", "Invalid DefaultInboundTeamId format.");
                }

                if (_tenantTeamLookupReader is not null)
                {
                    var exists = await _tenantTeamLookupReader.IsActiveTeamInTenantAsync(
                        tenantId.Value,
                        resolvedTeamId,
                        ct
                    );
                    if (!exists)
                    {
                        return Error.Validation(
                            "CRM_INVALID_TEAM_ID",
                            "DefaultInboundTeamId does not reference an active team in this tenant."
                        );
                    }
                }

                tenantSettings.DefaultInboundTeamId = resolvedTeamId;
            }
        }

        if (request.CustomFieldsConfigJson is not null)
        {
            var mergedConfigResult = ResolveAndProtectCustomFieldsConfigJson(
                tenantSettings.CustomFieldsConfigJson,
                request.CustomFieldsConfigJson
            );
            if (mergedConfigResult.IsFailure)
            {
                return mergedConfigResult.Error;
            }

            if (
                !mergedConfigResult.Value.CrmRolesPreserved
                && HasCrmRolesChanged(
                    tenantSettings.CustomFieldsConfigJson,
                    mergedConfigResult.Value.Json
                )
                && !_currentUser.IsSystemProtectedAdmin
                && !_currentUser.HasPermission("crm.workflow_roles.manage")
            )
            {
                return Error.Forbidden(
                    "CRM_WORKFLOW_ROLES_MANAGE_FORBIDDEN",
                    "Modifying CRM workflow roles and principals requires the 'crm.workflow_roles.manage' permission."
                );
            }

            tenantSettings.CustomFieldsConfigJson = mergedConfigResult.Value.Json;
        }

        await _settingsRepository.UpdateTenantSettingsAsync(tenantSettings, ct);

        var userId = _currentUser.Id ?? Guid.Empty;
        var userPrefs = await _settingsRepository.GetOrCreateUserPreferencesAsync(
            tenantId.Value,
            userId,
            ct
        );

        return await GetCrmSettingsQueryHandler.BuildResponseAsync(
            tenantSettings,
            userPrefs,
            _currencyExchangeService,
            _capabilityResolver,
            tenantId.Value,
            ct,
            _idEncryption
        );
    }
}
