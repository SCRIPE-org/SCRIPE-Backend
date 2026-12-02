namespace Identity.Application.DTOs.Auth;

/// <summary>Request body for POST /signup/abandon</summary>
public sealed record AbandonSignupSessionRequest(string SignupRef);
