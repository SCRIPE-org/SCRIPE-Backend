namespace Identity.Application.DTOs.Auth;

/// <summary>Request body for POST /signup/send-otp</summary>
public sealed record SendSignupOtpRequest(string Email);
