namespace Identity.Application.Commands.OAuthApplication;

/// <summary>
/// Result of secret regeneration — matches frontend RegenerateSecretResultJson.
/// </summary>
public sealed record RegenerateOAuthSecretResult(string ClientId, string NewClientSecret);
