namespace API.Controllers;

/// <summary>
/// Request payload for switching the active tenant context of an operator.
/// </summary>
/// <param name="TargetTenantId">The encrypted target tenant identifier.</param>
public sealed record SwitchTenantContextRequest(string TargetTenantId);
