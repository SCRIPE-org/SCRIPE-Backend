using API.Extensions;
using API.Filters;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using CRM.Application.Accounts.Commands;
using CRM.Application.Accounts.DTOs;
using CRM.Application.Accounts.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers.CRM;

/// <summary>
/// CRM Commercial Accounts 360 management endpoints.
/// Governed by D4/B Row-Level Security, PartyKernel Organization references, and Concurrency.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/crm/accounts")]
[BelongsToModule("CRM")]
[Resource("crm.accounts")]
[Authorize]
[EnableRateLimiting("per-user")]
public class AccountsController : ControllerBase
{
    private readonly ISender _mediator;

    /// <summary>
    /// Initializes a new instance of the <see cref="AccountsController"/> class.
    /// </summary>
    /// <param name="mediator">AstraFlow mediator sender.</param>
    public AccountsController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Gets a paged list of commercial accounts visible to caller under D4/B rules.
    /// </summary>
    [HttpGet]
    [PermissionRequired("crm.accounts.read")]
    public async Task<IActionResult> GetAccounts(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] string? tierCode = null,
        CancellationToken ct = default)
    {
        pageSize = Math.Clamp(pageSize, 1, 100);
        var query = new GetAccountsQuery(Page: page, PageSize: pageSize, Search: search, TierCode: tierCode);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Searches or lists candidate Organization or Person records from the platform directory for CRM dropdowns.
    /// </summary>
    [HttpGet("parties")]
    [PermissionRequired("crm.accounts.read")]
    public async Task<IActionResult> LookupCandidateParties(
        [FromQuery] string? search = null,
        [FromQuery] string? partyKind = null,
        CancellationToken ct = default)
    {
        var query = new LookupCandidatePartiesQuery(Search: search, PartyKind: partyKind);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Gets a 360 overview of an account by ID including linked contacts and active opportunities.
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("crm.accounts.read")]
    public async Task<IActionResult> GetAccountById(string id, CancellationToken ct = default)
    {
        var query = new GetAccountByIdQuery(id);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Creates a new commercial account projection linked to an organization party (or creates the organization inline).
    /// </summary>
    [HttpPost]
    [PermissionRequired("crm.accounts.create")]
    public async Task<IActionResult> CreateAccount(
        [FromBody] CreateAccountRequestDto request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey = null,
        CancellationToken ct = default)
    {
        var command = new CreateAccountCommand(
            PartyId: request.PartyId,
            CommercialTierCode: request.CommercialTierCode,
            PreferredCurrencyCode: request.PreferredCurrencyCode ?? "SAR",
            CommercialNotes: request.CommercialNotes,
            OwnerUserId: request.OwnerUserId,
            OwnerTeamId: request.OwnerTeamId,
            OrganizationNameEn: request.OrganizationNameEn,
            OrganizationNameAr: request.OrganizationNameAr,
            Email: request.Email,
            Phone: request.Phone,
            IdempotencyKey: this.GetIdempotencyKeyOrEmpty(idempotencyKey)
        );

        var result = await _mediator.Send(command, ct);
        return this.ToIdempotentCreatedAtActionResult(
            result,
            dto => dto.IsReplay,
            nameof(GetAccountById),
            dto => new { id = dto.Id });
    }

    /// <summary>
    /// Updates commercial account details (tier, currency, notes, owner).
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("crm.accounts.update")]
    public async Task<IActionResult> UpdateAccount(
        string id,
        [FromBody] UpdateAccountRequestDto request,
        CancellationToken ct = default)
    {
        var command = new UpdateAccountCommand(
            Id: id,
            CommercialTierCode: request.CommercialTierCode,
            PreferredCurrencyCode: request.PreferredCurrencyCode,
            CommercialNotes: request.CommercialNotes,
            OwnerUserId: request.OwnerUserId,
            OwnerTeamId: request.OwnerTeamId,
            ExpectedRowVersion: request.ExpectedRowVersion
        );

        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}

/// <summary>
/// Request payload for creating a new commercial account projection.
/// </summary>
public sealed record CreateAccountRequestDto(
    string? PartyId = null,
    string? CommercialTierCode = "Standard",
    string? PreferredCurrencyCode = "SAR",
    string? CommercialNotes = null,
    string? OwnerUserId = null,
    string? OwnerTeamId = null,
    string? OrganizationNameEn = null,
    string? OrganizationNameAr = null,
    string? Email = null,
    string? Phone = null
);

/// <summary>
/// Request payload for updating an existing commercial account projection.
/// </summary>
/// <param name="CommercialTierCode">Updated commercial tier code.</param>
/// <param name="PreferredCurrencyCode">Updated ISO currency code.</param>
/// <param name="CommercialNotes">Updated commercial notes.</param>
/// <param name="OwnerUserId">Updated assigned owner user ID.</param>
/// <param name="OwnerTeamId">Updated assigned team ID under D4/B.</param>
/// <param name="ExpectedRowVersion">Base64 concurrency token to prevent lost updates.</param>
public sealed record UpdateAccountRequestDto(
    string? CommercialTierCode = null,
    string? PreferredCurrencyCode = null,
    string? CommercialNotes = null,
    string? OwnerUserId = null,
    string? OwnerTeamId = null,
    string? ExpectedRowVersion = null
);
