using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Account;

/// <summary>
/// Request payload for POST /api/v1/account/plan/actions (e.g. RotateSupportPin, RequestRoleAccess, RequestEditionUpgrade).
/// </summary>
/// <param name="ActionType">Plan workflow action type identifier.</param>
/// <param name="TargetCode">Optional target feature, quota, or edition code.</param>
/// <param name="Notes">Optional request notes.</param>
public sealed record CreateAccountPlanActionRequest(
    [Required] [MaxLength(64)] string ActionType,
    [MaxLength(128)] string? TargetCode = null,
    [MaxLength(500)] string? Notes = null
);
