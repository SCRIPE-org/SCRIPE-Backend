namespace API.Controllers;

/// <summary>
/// Request DTO for resending setup email.
/// </summary>
public sealed record ResendSetupEmailRequest(string AdminId);
