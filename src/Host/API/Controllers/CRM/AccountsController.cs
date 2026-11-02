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
    private readonly IIdEncryptionService _idEncryption;

    public AccountsController(ISender mediator, IIdEncryptionService idEncryption)
    {
        _mediator = mediator;
        _idEncryption = idEncryption;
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
    /// Creates a new commercial account projection linked to an organization party.
    /// </summary>
    [HttpPost]
    [PermissionRequired("crm.accounts.create")]
    public async Task<IActionResult> CreateAccount(
        [FromBody] CreateAccountRequestDto request,
        CancellationToken ct = default)
    {
        var command = new CreateAccountCommand(
            PartyId: request.PartyId,
            CommercialTierCode: request.CommercialTierCode,
            PreferredCurrencyCode: request.PreferredCurrencyCode ?? "SAR",
            CommercialNotes: request.CommercialNotes,
            OwnerUserId: request.OwnerUserId,
            OwnerTeamId: request.OwnerTeamId
        );

        var result = await _mediator.Send(command, ct);
        return result.IsSuccess
            ? CreatedAtAction(nameof(GetAccountById), new { id = result.Value.Id }, result.Value)
            : this.ErrorResult(result.Error);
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
            RowVersion: request.RowVersion
        );

        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}

public sealed record CreateAccountRequestDto(
    string PartyId,
    string? CommercialTierCode = "Standard",
    string? PreferredCurrencyCode = "SAR",
    string? CommercialNotes = null,
    string? OwnerUserId = null,
    string? OwnerTeamId = null
);

public sealed record UpdateAccountRequestDto(
    string? CommercialTierCode = null,
    string? PreferredCurrencyCode = null,
    string? CommercialNotes = null,
    string? OwnerUserId = null,
    string? OwnerTeamId = null,
    byte[]? RowVersion = null
);
