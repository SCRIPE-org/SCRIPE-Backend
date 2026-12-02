namespace Core.Application.Idempotency;

/// <summary>
/// Marker interface declaring that a command's response contains sensitive cryptographic credentials,
/// session tokens, passwords, or single-use challenge material (e.g. JWT access/refresh tokens, OTPs,
/// API keys, SAML assertions).
/// Commands implementing this interface MUST NOT have their response snapshots stored or replayed
/// from a durable or cache receipt store (<see cref="IIdempotentCommand.IsResponseCacheable"/> MUST evaluate to false).
/// </summary>
public interface IContainsSecretsInResponse { }
