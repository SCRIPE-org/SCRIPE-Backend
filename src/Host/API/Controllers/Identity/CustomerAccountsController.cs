using API.Extensions;
using API.Helpers;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using global::Identity.Application.Commands.CustomerAccount;
using global::Identity.Application.DTOs.CustomerAccount;
using global::Identity.Application.Queries.CustomerAccount;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Customer account endpoints for CRUD, activation, unlocking, and bulk operations.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/customer-accounts")]
[Authorize]
[BelongsToModule("Identity")]
[API.Filters.Resource("customer-accounts")]
[EnableRateLimiting("per-user")]
public sealed class CustomerAccountsController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly IIdEncryptionService _idEncryption;

    /// <summary>Initializes a new instance of <see cref="CustomerAccountsController"/>.</summary>
    public CustomerAccountsController(ISender mediator, IIdEncryptionService idEncryption)
    {
        _mediator = mediator;
        _idEncryption = idEncryption;
    }

    /// <summary>
    /// Get the authenticated customer's own profile
    /// </summary>
    [HttpGet("current")]
    [CustomerAccountOnly]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(CustomerAccountResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetCurrentCustomerAccount()
    {
        var query = new GetCurrentCustomerAccountQuery();
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get paginated list of customer accounts
    /// </summary>
    [HttpGet]
    [AdminOnly]
    [PermissionRequired("customer-accounts.view")]
    [ProducesResponseType(
        typeof(PagedResult<CustomerAccountListResponse>),
        StatusCodes.Status200OK
    )]
    public async Task<IActionResult> GetCustomerAccounts(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] bool? isActive = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDirection = null
    )
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var query = new GetCustomerAccountsQuery(
            page,
            pageSize,
            search,
            isActive,
            sortBy,
            sortDirection
        );
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get customer account by ID
    /// </summary>
    [HttpGet("{id}")]
    [AdminOnly]
    [PermissionRequired("customer-accounts.view")]
    [ProducesResponseType(typeof(CustomerAccountResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetCustomerAccount(string id)
    {
        var query = new GetCustomerAccountByIdQuery(id);
        var result = await _mediator.Send(query);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Update customer account
    /// </summary>
    [HttpPut("{id}")]
    [AdminOnly]
    [PermissionRequired("customer-accounts.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateCustomerAccount(
        string id,
        [FromBody] UpdateCustomerAccountRequest request
    )
    {
        var command = new UpdateCustomerAccountCommand(
            id,
            request.FirstName,
            request.LastName,
            request.MiddleName,
            request.BirthDate,
            request.Gender,
            request.Country,
            request.Government,
            request.City,
            request.Notes
        );

        var result = await _mediator.Send(command);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Delete customer account (soft delete)
    /// </summary>
    [HttpDelete("{id}")]
    [AdminOnly]
    [PermissionRequired("customer-accounts.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteCustomerAccount(string id)
    {
        var command = new DeleteCustomerAccountCommand(id);
        var result = await _mediator.Send(command);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Activate or deactivate customer account
    /// </summary>
    [HttpPatch("{id}/active")]
    [AdminOnly]
    [PermissionRequired("customer-accounts.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SetCustomerAccountActive(string id, [FromBody] bool isActive)
    {
        var command = new SetCustomerAccountActiveCommand(id, isActive);
        var result = await _mediator.Send(command);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Unlock a locked customer account
    /// </summary>
    [HttpPost("{id}/unlock")]
    [AdminOnly]
    [PermissionRequired("customer-accounts.unlock")]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("mutation-api")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UnlockCustomerAccount(
        string id,
        [FromBody(
            EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow
        )]
            UnlockCustomerAccountRequest? request = null
    )
    {
        var command = new UnlockCustomerAccountCommand(id, request?.Reason);
        var result = await _mediator.Send(command);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>Optional payload when unlocking a customer account.</summary>
    /// <param name="Reason">Optional administrative audit reason for unlocking the account.</param>
    public sealed record UnlockCustomerAccountRequest(string? Reason = null);

    /// <summary>
    /// Activate selected customer accounts
    /// </summary>
    [HttpPost("bulk/activate")]
    [AdminOnly]
    [PermissionRequired("customer-accounts.update")]
    [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
    public async Task<IActionResult> BulkActivate([FromBody] BulkIdsRequest ids)
    {
        var decryptedIds = DecryptIds(ids);
        if (decryptedIds.Count == 0)
            return BadRequest("No valid customer account IDs provided.");
        var command = new BulkUpdateCustomerAccountsStatusCommand(decryptedIds, true);
        var result = await _mediator.Send(command);
        return this.ToIdempotentOkResult(result);
    }

    /// <summary>
    /// Deactivate selected customer accounts
    /// </summary>
    [HttpPost("bulk/deactivate")]
    [AdminOnly]
    [PermissionRequired("customer-accounts.update")]
    [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
    public async Task<IActionResult> BulkDeactivate([FromBody] BulkIdsRequest ids)
    {
        var decryptedIds = DecryptIds(ids);
        if (decryptedIds.Count == 0)
            return BadRequest("No valid customer account IDs provided.");
        var command = new BulkUpdateCustomerAccountsStatusCommand(decryptedIds, false);
        var result = await _mediator.Send(command);
        return this.ToIdempotentOkResult(result);
    }

    /// <summary>
    /// Delete selected customer accounts (Soft Delete)
    /// </summary>
    [HttpPost("bulk/delete")]
    [AdminOnly]
    [PermissionRequired("customer-accounts.delete")]
    [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
    public async Task<IActionResult> BulkDelete([FromBody] BulkIdsRequest ids)
    {
        var decryptedIds = DecryptIds(ids);
        if (decryptedIds.Count == 0)
            return BadRequest("No valid customer account IDs provided.");
        var command = new BulkDeleteCustomerAccountsCommand(decryptedIds);
        var result = await _mediator.Send(command);
        return this.ToIdempotentOkResult(result);
    }

    private List<Guid> DecryptIds(IEnumerable<string> ids)
    {
        return ids.Select(id => _idEncryption.TryDecrypt(id) ?? Guid.Empty)
            .Where(g => g != Guid.Empty)
            .Distinct()
            .ToList();
    }

    /// <summary>
    /// Activate ALL matching customer accounts (Scoped to Tenant)
    /// </summary>
    [HttpPost("bulk/activate-all")]
    [AdminOnly]
    [PermissionRequired("customer-accounts.update")]
    [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
    public async Task<IActionResult> BulkActivateAll(
        [FromBody] BulkCustomerAccountsFilterRequest filter
    )
    {
        var command = new BulkUpdateCustomerAccountsStatusCommand(
            null,
            true,
            filter.Search,
            filter.IsActive
        );
        var result = await _mediator.Send(command);
        return this.ToIdempotentOkResult(result);
    }

    /// <summary>
    /// Deactivate ALL matching customer accounts (Scoped to Tenant)
    /// </summary>
    [HttpPost("bulk/deactivate-all")]
    [AdminOnly]
    [PermissionRequired("customer-accounts.update")]
    [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
    public async Task<IActionResult> BulkDeactivateAll(
        [FromBody] BulkCustomerAccountsFilterRequest filter
    )
    {
        var command = new BulkUpdateCustomerAccountsStatusCommand(
            null,
            false,
            filter.Search,
            filter.IsActive
        );
        var result = await _mediator.Send(command);
        return this.ToIdempotentOkResult(result);
    }

    /// <summary>
    /// Delete ALL matching customer accounts (Scoped to Tenant)
    /// </summary>
    [HttpPost("bulk/delete-all")]
    [AdminOnly]
    [PermissionRequired("customer-accounts.delete")]
    [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
    public async Task<IActionResult> BulkDeleteAll(
        [FromBody] BulkCustomerAccountsFilterRequest filter
    )
    {
        var command = new BulkDeleteCustomerAccountsCommand(null, filter.Search, filter.IsActive);
        var result = await _mediator.Send(command);
        return this.ToIdempotentOkResult(result);
    }
}
