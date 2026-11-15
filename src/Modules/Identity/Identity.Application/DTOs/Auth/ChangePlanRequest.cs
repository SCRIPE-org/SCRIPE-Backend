namespace Identity.Application.DTOs.Auth;

/// <summary>Request body for POST /signup/change-plan</summary>
public sealed record ChangePlanRequest(
    string SignupRef,
    string NewEditionId,
    string? BillingCycle,
    string? Currency
);
