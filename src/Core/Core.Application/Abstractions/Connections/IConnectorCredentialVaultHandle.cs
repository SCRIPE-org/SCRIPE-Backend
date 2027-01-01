namespace Core.Application.Abstractions.Connections;

/// <summary>
/// Scoped, use-only credential custody handle returned by <see cref="IConnectorCredentialVault"/>.
/// Separates operational use custody from administrative secret management and never exposes raw
/// secret material via logging or <see cref="object.ToString()"/>.
/// </summary>
public interface IConnectorCredentialVaultHandle
{
    /// <summary>Bound connection record identifier.</summary>
    Guid ConnectionId { get; }

    /// <summary>Owning tenant identifier.</summary>
    Guid TenantId { get; }

    /// <summary>Canonical provider key bound to this credential.</summary>
    string ProviderKey { get; }

    /// <summary>Adapter contract version bound at acquisition/refresh time.</summary>
    string ContractVersion { get; }

    /// <summary>Verified external account or merchant identifier bound to this handle.</summary>
    string ExternalAccountId { get; }

    /// <summary>Optional UTC expiration timestamp for refreshable access credentials.</summary>
    DateTimeOffset? ExpiresAtUtc { get; }

    /// <summary>Indicates the handle grants operational use only and never administrative custody.</summary>
    bool IsUseOnly { get; }

    /// <summary>Capabilities permitted by this credential handle.</summary>
    IReadOnlySet<string> AllowedCapabilities { get; }

    /// <summary>Purposes permitted by this credential handle.</summary>
    IReadOnlySet<string> AllowedPurposes { get; }

    /// <summary>Returns <see langword="true"/> when the credential is expired at <paramref name="utcNow"/>.</summary>
    bool IsExpiredAt(DateTimeOffset utcNow);
}

/// <summary>
/// Outcome status for credential vault acquisition or refresh operations.
/// </summary>
public enum ConnectorCredentialAcquireStatus
{
    Acquired = 0,
    NotFound = 1,
    Revoked = 2,
    ScopeDenied = 3,
    TransientFailure = 4,
    Unavailable = 5,
}

/// <summary>
/// Result of acquiring or refreshing a scoped use-only credential handle.
/// </summary>
public sealed record ConnectorCredentialAcquireResult(
    ConnectorCredentialAcquireStatus Status,
    IConnectorCredentialVaultHandle? Handle = null,
    string? DiagnosticCode = null
)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"ConnectorCredentialAcquireResult(Status={Status}, HasHandle={Handle is not null}, DiagnosticCode={DiagnosticCode})";
}

/// <summary>
/// Credential custody boundary isolating raw secret storage from connector callers.
/// </summary>
public interface IConnectorCredentialVault
{
    /// <summary>Acquires a use-only credential handle scoped to <paramref name="context"/>.</summary>
    Task<ConnectorCredentialAcquireResult> AcquireUseOnlyHandleAsync(
        ConnectorOperationContext context,
        CancellationToken ct = default
    );

    /// <summary>Refreshes an expired use-only credential handle.</summary>
    Task<ConnectorCredentialAcquireResult> RefreshUseOnlyHandleAsync(
        ConnectorOperationContext context,
        IConnectorCredentialVaultHandle staleHandle,
        CancellationToken ct = default
    );
}
