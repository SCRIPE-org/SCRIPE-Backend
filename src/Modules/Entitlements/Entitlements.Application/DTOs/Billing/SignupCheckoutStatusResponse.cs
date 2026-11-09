namespace Entitlements.Application.DTOs;

/// <summary>
/// Public-safe status returned to the signup completion page.
/// </summary>
public sealed record SignupCheckoutStatusResponse(
    string Status,
    string SupportReference,
    string Message
);
