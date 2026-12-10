using API.Extensions;
using API.Filters;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using CRM.Application.Commands.Settings;
using CRM.Application.DTOs;
using CRM.Application.DTOs.Settings;
using CRM.Application.Queries.Settings;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers.CRM;

/// <summary>
/// CRM Module Settings &amp; Multi-Currency Exchange Configuration endpoints.
/// Provides server-side persistence for tenant-wide CRM governance rules, base currency,
/// cross-module integrations, per-user workspace preference overrides, and live exchange rates.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/crm/settings")]
[BelongsToModule("CRM")]
[Resource("crm.settings")]
[Authorize]
[EnableRateLimiting("per-user")]
public class SettingsController : ControllerBase
{
    private readonly ISender _mediator;

    /// <summary>
    /// Initializes a new instance of SettingsController.
    /// </summary>
    public SettingsController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Gets the current tenant's CRM settings, the caller's user preference overrides, and live exchange rates.
    /// </summary>
    [HttpGet]
    [PermissionRequired("crm.overview.read")]
    public async Task<IActionResult> GetSettings(CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetCrmSettingsQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Gets the caller's server-authoritative CRM record access scope summary (Option D Bound Grant ceiling).
    /// </summary>
    [HttpGet("access-scope")]
    [PermissionRequired("crm.overview.read")]
    [ProducesResponseType(typeof(CrmAccessScopeSummaryDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAccessScope(
        [FromQuery] string? entityType = null,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new GetCrmAccessScopeQuery(entityType), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Gets the server-authoritative CRM workflow &amp; governance catalog (rules, principals, permissions, fields, operators, default roles).
    /// </summary>
    [HttpGet("governance-catalog")]
    [PermissionRequired("crm.overview.read")]
    public async Task<IActionResult> GetGovernanceCatalog(CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetCrmGovernanceCatalogQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Searches active, tenant-scoped CRM assignees (users/admins and teams) with encrypted wire IDs.
    /// Enforces CRM PBAC inside the query handler across active CRM read/assign/followup permissions.
    /// </summary>
    [HttpGet("assignees")]
    [PermissionRequired("crm.overview.read")]
    [ProducesResponseType(typeof(IReadOnlyList<CrmAssigneeLookupItemDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> LookupAssignees(
        [FromQuery] string? search = null,
        [FromQuery] string? kind = null,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new LookupCrmAssigneesQuery(search, kind), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Updates tenant-wide CRM configuration across all 4 governance domains.
    /// </summary>
    [HttpPut("tenant")]
    [PermissionRequired("crm.settings.manage")]
    public async Task<IActionResult> UpdateTenantSettings(
        [FromBody] UpdateCrmTenantSettingsRequestDto request,
        CancellationToken ct = default
    )
    {
        var command = new UpdateCrmTenantSettingsCommand(
            BaseCurrencyCode: request.BaseCurrencyCode,
            DefaultDealCurrencyCode: request.DefaultDealCurrencyCode,
            AutoConvertAmountsToBase: request.AutoConvertAmountsToBase,
            ShowDualCurrencyBadges: request.ShowDualCurrencyBadges,
            StageGateStrictness: request.StageGateStrictness,
            RequireVerifiedPartyOnProposal: request.RequireVerifiedPartyOnProposal,
            RequireCloseNotesOnWin: request.RequireCloseNotesOnWin,
            DefaultLeadSource: request.DefaultLeadSource,
            SlaLeadResponseHours: request.SlaLeadResponseHours,
            StalledDealThresholdDays: request.StalledDealThresholdDays,
            AllowUserCurrencyOverride: request.AllowUserCurrencyOverride,
            SnapshotExchangeRateOnDealCreation: request.SnapshotExchangeRateOnDealCreation,
            DuplicateDetectionMode: request.DuplicateDetectionMode,
            LeadAutoAssignmentRule: request.LeadAutoAssignmentRule,
            EnableCatalogPricingQuoteHandoff: request.EnableCatalogPricingQuoteHandoff,
            EnableVenueAcademyCommercialHandoff: request.EnableVenueAcademyCommercialHandoff,
            AutoCreateWorkItemsOnStageMove: request.AutoCreateWorkItemsOnStageMove,
            DefaultCommunicationChannel: request.DefaultCommunicationChannel,
            AutoSyncPartyKernelOnConvert: request.AutoSyncPartyKernelOnConvert,
            CustomFieldsConfigJson: request.CustomFieldsConfigJson,
            ExpectedRowVersion: request.ExpectedRowVersion,
            DefaultDealViewMode: request.DefaultDealViewMode,
            DefaultPipelineCode: request.DefaultPipelineCode,
            CardDensity: request.CardDensity,
            ExchangeRatesJson: request.ExchangeRatesJson,
            LeadVisibilityDefault: request.LeadVisibilityDefault,
            OpportunityVisibilityDefault: request.OpportunityVisibilityDefault,
            AccountVisibilityDefault: request.AccountVisibilityDefault,
            ContactVisibilityDefault: request.ContactVisibilityDefault,
            ActivityVisibilityDefault: request.ActivityVisibilityDefault,
            DefaultInboundTeamId: request.DefaultInboundTeamId
        );

        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Updates the caller's personal CRM workspace preference overrides (personal currency override, default view mode, pipeline, density, notifications).
    /// </summary>
    [HttpPut("user")]
    [PermissionRequired("crm.overview.read")]
    public async Task<IActionResult> UpdateUserPreferences(
        [FromBody] UpdateCrmUserPreferencesRequestDto request,
        CancellationToken ct = default
    )
    {
        var command = new UpdateCrmUserPreferencesCommand(
            OverrideCurrencyCode: request.OverrideCurrencyCode,
            DefaultDealViewMode: request.DefaultDealViewMode,
            DefaultPipelineCode: request.DefaultPipelineCode,
            CardDensity: request.CardDensity,
            AutoConvertAmountsOverride: request.AutoConvertAmountsOverride,
            ShowDualCurrencyBadgesOverride: request.ShowDualCurrencyBadgesOverride,
            DailyDigestEnabled: request.DailyDigestEnabled,
            StageMoveNotificationsEnabled: request.StageMoveNotificationsEnabled,
            ExpectedRowVersion: request.ExpectedRowVersion
        );

        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}
