namespace AstraFlow.Security;

/// <summary>
/// Marks a property or field as sensitive (e.g., credentials, secrets, hashes) for security classification,
/// redaction policies, and audit logging.
/// </summary>
[AttributeUsage(
    AttributeTargets.Property | AttributeTargets.Field,
    AllowMultiple = false,
    Inherited = true
)]
public sealed class AstraSensitiveAttribute : Attribute { }

/// <summary>
/// Marks a property or field for automatic value redaction during logging or telemetry serialization.
/// </summary>
[AttributeUsage(
    AttributeTargets.Property | AttributeTargets.Field,
    AllowMultiple = false,
    Inherited = true
)]
public sealed class AstraRedactAttribute : Attribute { }
