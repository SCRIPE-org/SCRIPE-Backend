using API.Extensions;
using global::Identity.Application.Commands.Account;
using global::Identity.Application.DTOs.Account;
using global::Identity.Application.Queries.Account;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// Governance, delegations, and subscription plan endpoints for <see cref="AccountController"/>.
/// </summary>
public sealed partial class AccountController
{
    /// <summary>
    /// Retrieves assigned roles, effective permission provenance, and authority delegations.
    /// </summary>
    [HttpGet("governance")]
    [ProducesResponseType(typeof(AccountGovernanceDto), StatusCodes.Status200OK)]
    public Task<IActionResult> GetGovernance(CancellationToken ct) =>
        SendResult(new GetAccountGovernanceQuery(), ct);

    /// <summary>
    /// Searches administrator colleagues strictly within the caller's tenancy boundary
    /// (or platform scope for Platform Sovereign administrators) for authority delegation.
    /// </summary>
    [HttpGet("colleagues")]
    [ProducesResponseType(typeof(IReadOnlyList<AccountColleagueOptionDto>), StatusCodes.Status200OK)]
    public Task<IActionResult> SearchColleagues(
        [FromQuery(Name = "q")] string? q = null,
        [FromQuery] string? search = null,
        [FromQuery] int limit = 25,
        CancellationToken ct = default
    ) => SendResult(new GetAccountColleaguesQuery(q ?? search, Math.Clamp(limit, 1, 50)), ct);

    /// <summary>
    /// Executes a governance action such as creating a timed authority delegation.
    /// </summary>
    [HttpPost("governance")]
    [HttpPost("governance/actions")]
    [ProducesResponseType(typeof(AccountDelegationItemDto), StatusCodes.Status200OK)]
    public Task<IActionResult> CreateGovernanceAction(
        [FromBody] CreateAccountGovernanceActionRequest request,
        CancellationToken ct
    ) => SendIdempotentResult(new CreateAccountGovernanceActionCommand(request), ct);

    /// <summary>
    /// Revokes a delegated authority grant by encrypted identifier.
    /// </summary>
    [HttpDelete("governance/{delegationId}")]
    [HttpDelete("governance/delegations/{delegationId}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> RevokeDelegation(string delegationId, CancellationToken ct)
    {
        var result = await _sender.Send(new RevokeAccountDelegationCommand(delegationId), ct);
        return this.ToIdempotentOkResult(
            result,
            new { message = "Authority delegation revoked." }
        );
    }

    /// <summary>
    /// Retrieves subscription edition, enabled capabilities, and live quota gauges.
    /// </summary>
    [HttpGet("plan")]
    [ProducesResponseType(typeof(AccountPlanDto), StatusCodes.Status200OK)]
    public Task<IActionResult> GetPlan(CancellationToken ct) =>
        SendResult(new GetAccountPlanQuery(), ct);

    /// <summary>
    /// Executes a plan workflow action such as rotating the support verification PIN.
    /// </summary>
    [HttpPost("plan")]
    [HttpPost("plan/actions")]
    [ProducesResponseType(typeof(AccountPlanDto), StatusCodes.Status200OK)]
    public Task<IActionResult> SubmitPlanAction(
        [FromBody] CreateAccountPlanActionRequest request,
        CancellationToken ct
    ) => SendIdempotentResult(new CreateAccountPlanActionCommand(request), ct);
}
