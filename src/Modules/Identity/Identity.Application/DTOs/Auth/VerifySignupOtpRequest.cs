namespace Identity.Application.DTOs.Auth;

/// <summary>Request body for POST /signup/verify-otp</summary>
public sealed record VerifySignupOtpRequest(string Email, string Code);
