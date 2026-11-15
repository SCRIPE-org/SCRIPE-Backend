namespace Identity.Application.DTOs.Auth;

/// <summary>Request body for POST /signup/complete-session</summary>
/// <param name="SignupRef">The signupRef returned during registration (from sessionStorage).</param>
public sealed record CompleteSignupSessionRequest(
    string SignupRef
);
