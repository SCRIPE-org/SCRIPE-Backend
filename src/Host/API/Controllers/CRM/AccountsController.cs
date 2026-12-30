using API.Extensions;
using API.Filters;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using CRM.Application.Commands.Accounts;
using CRM.Application.DTOs.Accounts;
using CRM.Application.Queries.Accounts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers.CRM;

/// <summary>
/// CRM Commercial Accounts 360 management endpoints.
/// Governed by D4/B Row-Level Security, Contacts Organization references, and Concurrency.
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
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null,
        [FromQuery] string? scope = null,
        [FromQuery] string? ownerUserId = null,
        [FromQuery] string? ownerTeamId = null,
        CancellationToken ct = default
    )
    {
        pageSize = Math.Clamp(pageSize, 1, 100);
        var query = new GetAccountsQuery(
            Page: page,
            PageSize: pageSize,
            Search: search,
            TierCode: tierCode,
            SortBy: sortBy,
            SortDirection: sortDirection,
            Scope: scope,
            OwnerUserId: ownerUserId,
            OwnerTeamId: ownerTeamId
        );
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Searches or lists candidate Organization or Person records from the platform directory for CRM dropdowns.
    /// </summary>
    [HttpGet("contacts")]
    [PermissionRequired("crm.overview.read")]
    public async Task<IActionResult> LookupCandidateContacts(
        [FromQuery] string? search = null,
        [FromQuery] string? canonicalContactKind = null,
        CancellationToken ct = default
    )
    {
        var query = new LookupCandidateContactsQuery(Search: search, CanonicalContactKind: canonicalContactKind);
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
    /// Creates a new commercial account projection linked to an organization contact (or creates the organization inline).
    /// </summary>
    [HttpPost]
    [PermissionRequired("crm.accounts.create")]
    public async Task<IActionResult> CreateAccount(
        [FromBody] CreateAccountRequestDto request,
        CancellationToken ct = default
    )
    {
        var command = new CreateAccountCommand(
            CanonicalContactId: request.CanonicalContactId,
            CommercialTierCode: request.CommercialTierCode,
            PreferredCurrencyCode: request.PreferredCurrencyCode,
            CommercialNotes: request.CommercialNotes,
            OwnerUserId: request.OwnerUserId,
            OwnerTeamId: request.OwnerTeamId,
            OrganizationNameEn: request.OrganizationNameEn,
            OrganizationNameAr: request.OrganizationNameAr,
            Email: request.Email,
            Phone: request.Phone
        );

        var result = await _mediator.Send(command, ct);
        return this.ToIdempotentCreatedAtActionResult(
            result,
            dto => dto.IsReplay,
            nameof(GetAccountById),
            dto => new { id = dto.Id }
        );
    }

    /// <summary>
    /// Updates commercial account details (tier, currency, notes, owner) with durable idempotency.
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("crm.accounts.update")]
    public async Task<IActionResult> UpdateAccount(
        string id,
        [FromBody] UpdateAccountRequestDto request,
        CancellationToken ct = default
    )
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
        return this.ToIdempotentOkResult(result);
    }
}
