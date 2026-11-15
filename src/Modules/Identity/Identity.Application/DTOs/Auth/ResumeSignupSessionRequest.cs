namespace Identity.Application.DTOs.Auth;

/// <summary>Request body for POST /signup/resume</summary>
/// <param name="ResumeToken">Resume token (from query param or email link).</param>
public sealed record ResumeSignupSessionRequest(
    string ResumeToken
);
