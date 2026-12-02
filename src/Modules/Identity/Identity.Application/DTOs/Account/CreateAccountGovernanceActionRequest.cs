using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Account;

/// <summary>
/// Request payload for POST /api/v1/account/governance/actions.
/// </summary>
/// <param name="ActionType">Governance action verb (e.g., <c>DelegateAuthority</c>, <c>RequestRoleAccess</c>).</param>
/// <param name="TargetDelegateEmailOrId">Target administrator email or ID when delegating authority.</param>
/// <param name="Permissions">Optional permission subset to include in the governance action.</param>
/// <param name="StartsAtUtc">Optional UTC start timestamp for timed delegations.</param>
/// <param name="EndsAtUtc">Optional UTC end timestamp for timed delegations.</param>
/// <param name="Justification">Optional audit justification text.</param>
/// <param name="TargetAdminId">Optional encrypted target colleague administrator ID when delegating authority.</param>
/// <param name="IncidentTicketId">Incident reference ticket required for Break-Glass elevation actions.</param>
public sealed record CreateAccountGovernanceActionRequest(
    [Required] [MaxLength(32)] string ActionType,
    [MaxLength(128)] string? TargetDelegateEmailOrId = null,
    IReadOnlyList<string>? Permissions = null,
    DateTime? StartsAtUtc = null,
    DateTime? EndsAtUtc = null,
    [MaxLength(500)] string? Justification = null,
    [MaxLength(256)] string? TargetAdminId = null,
    [MaxLength(128)] string? IncidentTicketId = null
);
