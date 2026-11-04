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

    /// <summary>
    /// Initializes a new instance of the <see cref="AccountsController"/> class.
    /// </summary>
    /// <param name="mediator">AstraFlow mediator sender.</param>
    /// <param name="idEncryption">Identifier encryption and obfuscation service.</param>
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
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey = null,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
        {
            idempotencyKey = Request.Headers["X-Idempotency-Key"].FirstOrDefault();
        }

        if (string.IsNullOrWhiteSpace(idempotencyKey))
        {
            return StatusCode(StatusCodes.Status422UnprocessableEntity, new ErrorResponse(422, "CRM_IDEMPOTENCY_KEY_REQUIRED", "Idempotency-Key header is required."));
        }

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
            ExpectedRowVersion: request.ExpectedRowVersion
        );

        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}

/// <summary>
/// Request payload for creating a new commercial account projection.
/// </summary>
/// <param name="PartyId">Encrypted or raw PartyKernel organization identifier.</param>
/// <param name="CommercialTierCode">Commercial tier classification (default: Standard).</param>
/// <param name="PreferredCurrencyCode">ISO-4217 currency code (default: SAR).</param>
/// <param name="CommercialNotes">Optional commercial notes or account background.</param>
/// <param name="OwnerUserId">Optional assigned owner user ID.</param>
/// <param name="OwnerTeamId">Optional assigned team ID under D4/B.</param>
public sealed record CreateAccountRequestDto(
    string PartyId,
    string? CommercialTierCode = "Standard",
    string? PreferredCurrencyCode = "SAR",
    string? CommercialNotes = null,
    string? OwnerUserId = null,
    string? OwnerTeamId = null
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
