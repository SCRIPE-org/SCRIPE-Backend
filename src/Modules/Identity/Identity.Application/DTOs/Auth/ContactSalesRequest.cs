namespace Identity.Application.DTOs.Auth;

/// <summary>Request body for POST /signup/contact-sales.</summary>
/// <param name="CompanyName">Legal or commercial company name.</param>
/// <param name="ContactName">Full name of the primary contact person.</param>
/// <param name="Email">Contact email address.</param>
/// <param name="Phone">Optional contact phone number.</param>
/// <param name="EditionKey">Edition key slug the prospect expressed interest in (e.g. "enterprise").</param>
/// <param name="Message">Optional inquiry message from the prospect.</param>
/// <param name="BusinessType">Optional business vertical classification selected during onboarding.</param>
/// <param name="TeamSize">Optional team size bracket selected during onboarding.</param>
/// <param name="PrimaryPriority">Optional primary operational goal selected during onboarding.</param>
public sealed record ContactSalesRequest(
    string CompanyName,
    string ContactName,
    string Email,
    string? Phone,
    string? EditionKey,
    string? Message,
    // Discovery Intelligence from wizard Q1/Q2/Q3 (all optional)
    string? BusinessType = null,
    string? TeamSize = null,
    string? PrimaryPriority = null
);
