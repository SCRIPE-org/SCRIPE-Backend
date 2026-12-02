namespace Identity.Domain.Interfaces;

/// <summary>
/// Read-only projection of an enterprise SSO Identity Provider and whether the administrator has linked it.
/// </summary>
public sealed record AdminIdentityProviderLinkReadModel(
    Guid ProviderId,
    string DisplayName,
    string Slug,
    string ProtocolType,
    bool IsLinked,
    string? ExternalSubjectId,
    string? ExternalEmail,
    DateTime? LinkedAtUtc
);
