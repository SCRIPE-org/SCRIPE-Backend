namespace Identity.Application.Commands.OAuthApplication;

/// <summary>
/// Result of <see cref="CreateOAuthApplicationCommand"/> — includes the generated client credentials.
/// </summary>
public sealed record CreateOAuthApplicationResult(
    string Id,
    string ClientId,
    string? ClientSecret // Shown only once on creation
);
