using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// Repository abstraction for Sovereign Account World v3.0 bounded entities
/// (<see cref="AdminSecurityProfile"/>, <see cref="AdminPreference"/>, <see cref="AdminCredential"/>,
/// <see cref="AdminDelegation"/>, <see cref="AdminDevice"/>, <see cref="AdminSshKey"/>,
/// <see cref="AdminWebhook"/>, and <see cref="PersonalAccessToken"/>).
/// </summary>
public interface ISovereignAccountRepository
{
    /// <summary>Gets or initializes the 1:1 security profile for an administrator.</summary>
    Task<AdminSecurityProfile> GetOrCreateSecurityProfileAsync(Guid adminId, Guid? tenantId, CancellationToken ct = default);

    /// <summary>Gets or initializes the 1:1 preference record for an administrator.</summary>
    Task<AdminPreference> GetOrCreatePreferenceAsync(Guid adminId, Guid? tenantId, CancellationToken ct = default);

    /// <summary>Lists all active coaching, medical, and child-safeguarding credentials for an administrator.</summary>
    Task<IReadOnlyList<AdminCredential>> GetCredentialsAsync(Guid adminId, Guid? tenantId, CancellationToken ct = default);

    /// <summary>Adds a new coaching or safeguarding credential for an administrator.</summary>
    Task<AdminCredential> AddCredentialAsync(AdminCredential credential, CancellationToken ct = default);

    /// <summary>Soft-deletes a credential owned by the administrator.</summary>
    Task<bool> DeleteCredentialAsync(Guid adminId, Guid credentialId, CancellationToken ct = default);

    /// <summary>Lists all field hardware, pitch-side tablets, and wearable telemetry bridges for an administrator.</summary>
    Task<IReadOnlyList<AdminDevice>> GetDevicesAsync(Guid adminId, Guid? tenantId, CancellationToken ct = default);

    /// <summary>Registers a new field hardware device or telemetry bridge.</summary>
    Task<AdminDevice> AddDeviceAsync(AdminDevice device, CancellationToken ct = default);

    /// <summary>Triggers an offline stadium dead-zone sync or revokes a field hardware device.</summary>
    Task<bool> DeleteOrSyncDeviceAsync(Guid adminId, Guid deviceId, bool syncOnly, CancellationToken ct = default);

    /// <summary>Lists all Acting-As delegations, succession rules, and break-glass logs involving the administrator.</summary>
    Task<IReadOnlyList<AdminDelegation>> GetDelegationsAsync(Guid adminId, Guid? tenantId, CancellationToken ct = default);

    /// <summary>Creates a new time-bounded Acting-As delegation or break-glass request.</summary>
    Task<AdminDelegation> AddDelegationAsync(AdminDelegation delegation, CancellationToken ct = default);

    /// <summary>Revokes an active Acting-As delegation owned by the administrator.</summary>
    Task<bool> RevokeDelegationAsync(Guid adminId, Guid delegationId, CancellationToken ct = default);

    /// <summary>Lists all Personal Access Tokens (PATs) for an administrator.</summary>
    Task<IReadOnlyList<PersonalAccessToken>> GetPersonalAccessTokensAsync(Guid adminId, CancellationToken ct = default);

    /// <summary>Adds a new Personal Access Token (PAT) record.</summary>
    Task<PersonalAccessToken> AddPersonalAccessTokenAsync(PersonalAccessToken pat, CancellationToken ct = default);

    /// <summary>Revokes a Personal Access Token owned by the administrator.</summary>
    Task<bool> RevokePersonalAccessTokenAsync(Guid adminId, Guid tokenId, CancellationToken ct = default);

    /// <summary>Lists all registered SSH/GPG public keys for an administrator.</summary>
    Task<IReadOnlyList<AdminSshKey>> GetSshKeysAsync(Guid adminId, CancellationToken ct = default);

    /// <summary>Adds a new SSH/GPG public signing key.</summary>
    Task<AdminSshKey> AddSshKeyAsync(AdminSshKey sshKey, CancellationToken ct = default);

    /// <summary>Deletes an SSH/GPG key owned by the administrator.</summary>
    Task<bool> DeleteSshKeyAsync(Guid adminId, Guid sshKeyId, CancellationToken ct = default);

    /// <summary>Lists all personal HMAC-SHA256 webhooks for an administrator.</summary>
    Task<IReadOnlyList<AdminWebhook>> GetWebhooksAsync(Guid adminId, CancellationToken ct = default);

    /// <summary>Adds a new personal HMAC-SHA256 webhook.</summary>
    Task<AdminWebhook> AddWebhookAsync(AdminWebhook webhook, CancellationToken ct = default);

    /// <summary>Deletes a personal webhook owned by the administrator.</summary>
    Task<bool> DeleteWebhookAsync(Guid adminId, Guid webhookId, CancellationToken ct = default);
}
